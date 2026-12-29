using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using Offero.Application.Common;
using Offero.Application.Imports;
using Offero.Application.Notifications;
using Offero.Connectors;
using Offero.Connectors.Abstractions;
using Offero.Domain.Catalogue;
using Offero.Domain.Common;
using Offero.Domain.Imports;
using Offero.Domain.Sales;
using Offero.Infrastructure.Admin;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Imports;

/// <summary>
/// Runs a data source's connector and turns its items into sales:
/// compliance gate → fetch → per item: validate, match by external id, exact duplicate check
/// (fingerprint), fuzzy duplicate check (trigram similarity) → create/update → expire sales that
/// disappeared from the source. Every raw item and every error is stored with the run.
/// </summary>
internal sealed class ImportPipeline(
    OfferoDbContext db,
    NpgsqlDataSource dataSource,
    IConnectorRegistry connectors,
    TimeProvider time,
    IAlertTrigger alerts,
    ILogger<ImportPipeline> logger) : IImportPipeline
{
    /// <summary>Minimum pg_trgm similarity of two titles to flag a possible duplicate.</summary>
    public const double FuzzyThreshold = 0.6;

    /// <summary>A "running" run older than this is treated as crashed and does not block new runs.</summary>
    private static readonly TimeSpan StaleRunAfter = TimeSpan.FromHours(2);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Guid> RunAsync(Guid dataSourceId, ImportTrigger trigger, CancellationToken ct)
    {
        var source = await db.DataSources.AsNoTracking().Include(s => s.Retailer)
                         .FirstOrDefaultAsync(s => s.Id == dataSourceId, ct)
                     ?? throw new NotFoundException("Data source", dataSourceId);

        var now = time.GetUtcNow();
        var staleBefore = now - StaleRunAfter;
        if (await db.ImportRuns.AnyAsync(r => r.DataSourceId == dataSourceId && r.Status == ImportRunStatus.Running && r.StartedAt > staleBefore, ct))
        {
            throw new ConflictException("An import for this data source is already running.");
        }

        db.SystemActor = $"import:{source.Name}";
        var run = new ImportRun { DataSourceId = source.Id, Trigger = trigger, StartedAt = now };
        db.ImportRuns.Add(run);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();

        var state = new RunState(run.Id);
        try
        {
            await ExecuteAsync(source, state, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            db.ChangeTracker.Clear();
            state.Fail("cancelled", "The run was cancelled.");
            await FinishAsync(source.Id, state, CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Import {RunId} of data source {DataSource} failed", run.Id, source.Name);
            db.ChangeTracker.Clear();
            state.Fail("fetch", ex.Message);
        }

        await FinishAsync(source.Id, state, CancellationToken.None);
        if (source.AutoPublish && (state.Created > 0 || state.Updated > 0))
        {
            alerts.SalesMayHaveChanged();
        }
        logger.LogInformation(
            "Import {RunId} of {DataSource}: {Seen} seen, {Created} created, {Updated} updated, {Unchanged} unchanged, {Duplicate} duplicate, {Skipped} skipped, {Failed} failed, {Expired} expired",
            run.Id, source.Name, state.Seen, state.Created, state.Updated, state.Unchanged, state.Duplicate, state.Skipped, state.Failed, state.Expired);
        return run.Id;
    }

    private async Task ExecuteAsync(DataSource source, RunState state, CancellationToken ct)
    {
        var connector = connectors.Find(source.ConnectorType);
        if (connector is null)
        {
            state.Fail("configuration", $"Unknown connector type '{source.ConnectorType}'.");
            return;
        }
        if (connector.Capabilities.HasFlag(ConnectorCapabilities.RequiresTermsReview) && source.TermsReviewedAt is null)
        {
            state.Fail("compliance",
                "This connector needs a recorded review of the source's terms of use (and robots.txt where relevant) before it may run.");
            return;
        }

        JsonElement configuration;
        using (var document = JsonDocument.Parse(source.Configuration))
        {
            configuration = document.RootElement.Clone();
        }
        var problems = connector.ValidateConfiguration(configuration);
        if (problems.Count > 0)
        {
            state.Fail("configuration", string.Join(" ", problems));
            return;
        }

        var context = new ConnectorContext(source.Id, state.RunId, configuration, source.LastSuccessAt, source.Retailer.Name);
        await foreach (var item in connector.FetchAsync(context, ct).WithCancellation(ct))
        {
            state.Seen++;
            state.SeenRefs.Add(item.ExternalRef);
            await ProcessItemAsync(source, connector, item, state, ct);
        }

        if (source.ExpireWhenMissing)
        {
            await ExpireMissingAsync(source, state, ct);
        }
    }

    private async Task ProcessItemAsync(DataSource source, ISaleConnector connector, RawSaleItem item, RunState state, CancellationToken ct)
    {
        var payload = item.Payload.GetRawText();
        var hash = Hash(payload + "\n" + JsonSerializer.Serialize(item.Candidate, Json));

        ImportItemOutcome outcome;
        Guid? saleId = null;
        (string Code, string Message)? error = null;
        try
        {
            (outcome, saleId) = await ApplyAsync(source, connector, item, hash, ct);
        }
        catch (ItemProblemException ex)
        {
            outcome = ImportItemOutcome.Failed;
            error = ("invalid-item", ex.Message);
        }
        catch (DbUpdateException ex)
        {
            outcome = ImportItemOutcome.Failed;
            error = ("save", "Could not save the sale: " + (ex.InnerException?.Message ?? ex.Message));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            outcome = ImportItemOutcome.Failed;
            error = ("invalid-item", ex.Message);
        }
        db.ChangeTracker.Clear();

        state.Count(outcome);
        db.ImportItems.Add(new ImportItem
        {
            ImportRunId = state.RunId,
            ExternalRef = Truncate(item.ExternalRef, 500),
            SourceUrl = Truncate(item.SourceUrl, 2000),
            Payload = payload,
            PayloadHash = hash,
            Outcome = outcome,
            SaleId = saleId,
            FetchedAt = item.FetchedAt,
        });
        if (error is { } e)
        {
            db.ImportErrors.Add(new ImportError
            {
                ImportRunId = state.RunId, ExternalRef = Truncate(item.ExternalRef, 500), Code = e.Code,
                Message = Truncate(e.Message, 2000), At = time.GetUtcNow(),
            });
        }
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    private async Task<(ImportItemOutcome, Guid?)> ApplyAsync(
        DataSource source, ISaleConnector connector, RawSaleItem item, string hash, CancellationToken ct)
    {
        var candidate = item.Candidate ?? throw new ItemProblemException(item.Problem ?? "The connector could not map this item to a sale.");
        Validate(candidate, item.ExternalRef);
        var now = time.GetUtcNow();
        var alwaysReview = connector.Capabilities.HasFlag(ConnectorCapabilities.AlwaysReview);

        // 1. Same item seen before → update (expired sales are history and not matched).
        var existing = await db.Sales.AsTracking()
            .Include(s => s.Brands).Include(s => s.Categories).Include(s => s.Translations)
            .AsSplitQuery()
            .FirstOrDefaultAsync(s => s.DataSourceId == source.Id && s.ExternalRef == item.ExternalRef && s.Status != SaleStatus.Expired, ct);
        if (existing is not null)
        {
            existing.LastCheckedAt = now;
            if (existing.Status is SaleStatus.Removed or SaleStatus.Rejected)
            {
                await db.SaveChangesAsync(ct);
                return (ImportItemOutcome.Skipped, existing.Id); // staff decided against it; never revive
            }

            var lastHash = await db.ImportItems.AsNoTracking()
                .Where(i => i.SaleId == existing.Id)
                .OrderByDescending(i => i.Id)
                .Select(i => i.PayloadHash)
                .FirstOrDefaultAsync(ct);
            if (lastHash == hash)
            {
                await db.SaveChangesAsync(ct);
                return (ImportItemOutcome.Unchanged, existing.Id);
            }

            await MapAsync(existing, candidate, source.Retailer.Slug, ct);
            if (existing.Status == SaleStatus.Published && (!source.AutoPublish || alwaysReview))
            {
                existing.ChangeStatus(SaleStatus.PendingReview, now); // changed content is reviewed again
            }
            await db.SaveChangesAsync(ct);
            return (ImportItemOutcome.Updated, existing.Id);
        }

        if (candidate.EndsAt is { } end && end <= now)
        {
            return (ImportItemOutcome.Skipped, null); // already over: nothing to show
        }

        // 2. Exact duplicate of any sale (e.g. entered by hand) → do not create.
        var startsAt = candidate.StartsAt ?? now;
        var fingerprint = SaleFingerprint.Compute(source.Retailer.Slug, candidate.Title.Trim(), candidate.SaleType, startsAt);
        var exact = await db.Sales.AsNoTracking()
            .Where(s => s.Fingerprint == fingerprint && s.Status != SaleStatus.Removed)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(ct);
        if (exact is { } duplicateOf)
        {
            return (ImportItemOutcome.Duplicate, duplicateOf);
        }

        // 3. Similar sale of the same retailer at the same time → create, but send to review with a duplicate flag.
        var similar = await FindSimilarAsync(source.RetailerId, candidate.Title.Trim(), startsAt, candidate.EndsAt, ct);

        var sale = new Sale
        {
            RetailerId = source.RetailerId,
            DataSourceId = source.Id,
            ExternalRef = item.ExternalRef,
            StartsAt = startsAt,
            LastCheckedAt = now,
            IsSample = source.IsSample,
        };
        await MapAsync(sale, candidate, source.Retailer.Slug, ct);
        sale.ChangeStatus(SaleStatus.PendingReview, now);
        if (source.AutoPublish && !alwaysReview && similar.Count == 0)
        {
            sale.ChangeStatus(SaleStatus.Published, now);
        }
        db.Sales.Add(sale);
        foreach (var (otherId, score) in similar)
        {
            db.DuplicateCandidates.Add(new DuplicateCandidate
            {
                SaleId = sale.Id,
                CandidateOfSaleId = otherId,
                Score = Math.Round(score, 3),
                Reason = string.Create(CultureInfo.InvariantCulture,
                    $"Title {score:P0} similar, same retailer, overlapping dates."),
                CreatedAt = now,
            });
        }
        await db.SaveChangesAsync(ct);
        return (ImportItemOutcome.Created, sale.Id);
    }

    /// <summary>Copies the candidate onto the sale. Brands are matched to existing brands only; unknown names are ignored.</summary>
    private async Task MapAsync(Sale sale, SaleCandidate c, string retailerSlug, CancellationToken ct)
    {
        sale.Title = c.Title.Trim();
        sale.Description = AdminCatalogueService.Blank(c.Description);
        sale.Language = c.Language;
        sale.SaleType = c.SaleType;
        sale.Channel = c.Channel;
        sale.SetDiscount(c.DiscountMinPct, c.DiscountMaxPct, c.DiscountText);
        if (c.StartsAt is { } starts)
        {
            sale.StartsAt = starts;
        }
        sale.EndsAt = c.EndsAt is { } ends && ends > sale.StartsAt ? ends : null;
        sale.AppliesToAllStores = true;
        sale.SourceUrl = c.SourceUrl.Trim();
        sale.Fingerprint = SaleFingerprint.Compute(retailerSlug, sale.Title, sale.SaleType, sale.StartsAt);

        var brandNames = c.BrandNames.Select(b => b.Trim().ToLowerInvariant()).Where(b => b.Length > 0).Distinct().ToList();
        var brandSlugs = brandNames.Select(b => SaleFingerprint.Normalise(b).Replace(' ', '-')).ToList();
        List<Brand> brands = brandNames.Count == 0
            ? []
            : await db.Brands.AsTracking().Where(b => brandNames.Contains(b.Name.ToLower()) || brandSlugs.Contains(b.Slug)).ToListAsync(ct);
        var slugs = c.CategorySlugs.Distinct().ToList();
        List<Category> categories = slugs.Count == 0 ? [] : await db.Categories.AsTracking().Where(x => slugs.Contains(x.Slug)).ToListAsync(ct);
        AdminCatalogueService.SyncCollection(sale.Brands, brands);
        AdminCatalogueService.SyncCollection(sale.Categories, categories);

        var desired = c.Translations.Where(t => t.Locale != c.Language).GroupBy(t => t.Locale).ToDictionary(g => g.Key, g => g.First());
        foreach (var existing in sale.Translations.ToList())
        {
            if (desired.Remove(existing.Locale, out var update))
            {
                existing.Title = update.Title.Trim();
                existing.Description = AdminCatalogueService.Blank(update.Description);
            }
            else
            {
                sale.Translations.Remove(existing);
            }
        }
        foreach (var (locale, t) in desired)
        {
            sale.Translations.Add(new SaleTranslation
            {
                SaleId = sale.Id, Locale = locale, Title = t.Title.Trim(), Description = AdminCatalogueService.Blank(t.Description),
            });
        }
    }

    private static void Validate(SaleCandidate c, string externalRef)
    {
        var problems = new List<string>();
        var title = c.Title?.Trim() ?? "";
        if (title.Length is < 3 or > 200) problems.Add("title must be 3–200 characters");
        if (c.Description is { Length: > 4000 }) problems.Add("description is longer than 4000 characters");
        if (c.Language is not (Locales.German or Locales.English)) problems.Add("language must be de or en");
        if (!Enum.IsDefined(c.SaleType)) problems.Add("unknown sale type");
        if (!Enum.IsDefined(c.Channel)) problems.Add("unknown channel");
        if (!Uri.TryCreate(c.SourceUrl, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https") || c.SourceUrl.Length > 500)
            problems.Add("sourceUrl must be an http(s) address");
        if (c.DiscountMinPct is < 0 or > 100 || c.DiscountMaxPct is < 0 or > 100) problems.Add("discounts must be 0–100 %");
        if (c.DiscountMinPct is { } min && c.DiscountMaxPct is { } max && min > max) problems.Add("minimum discount is above the maximum");
        if (c.StartsAt is { } s && c.EndsAt is { } e && e <= s) problems.Add("the sale ends before it starts");
        if (c.Translations.Any(t => t.Locale is not (Locales.German or Locales.English) || string.IsNullOrWhiteSpace(t.Title) || t.Title.Length > 200))
            problems.Add("invalid translation");
        if (problems.Count > 0)
        {
            throw new ItemProblemException($"Item '{externalRef}': {string.Join("; ", problems)}.");
        }
    }

    private async Task<List<(Guid Id, double Score)>> FindSimilarAsync(
        Guid retailerId, string title, DateTimeOffset startsAt, DateTimeOffset? endsAt, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand("""
            SELECT id, similarity(title, $1)::double precision AS score
            FROM sales
            WHERE retailer_id = $2
              AND status IN (1, 2, 3)                                   -- draft, pending review, published
              AND similarity(title, $1) >= $3
              AND starts_at < COALESCE($5, 'infinity'::timestamptz)
              AND COALESCE(ends_at, 'infinity'::timestamptz) > $4
            ORDER BY score DESC
            LIMIT 5
            """);
        command.Parameters.Add(new NpgsqlParameter { Value = title, NpgsqlDbType = NpgsqlDbType.Text });
        command.Parameters.Add(new NpgsqlParameter { Value = retailerId, NpgsqlDbType = NpgsqlDbType.Uuid });
        command.Parameters.Add(new NpgsqlParameter { Value = FuzzyThreshold, NpgsqlDbType = NpgsqlDbType.Double });
        command.Parameters.Add(new NpgsqlParameter { Value = startsAt.UtcDateTime, NpgsqlDbType = NpgsqlDbType.TimestampTz });
        command.Parameters.Add(new NpgsqlParameter
        {
            Value = endsAt is { } e ? e.UtcDateTime : DBNull.Value, NpgsqlDbType = NpgsqlDbType.TimestampTz,
        });

        var result = new List<(Guid, double)>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add((reader.GetGuid(0), reader.GetDouble(1)));
        }
        return result;
    }

    private async Task ExpireMissingAsync(DataSource source, RunState state, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var seen = state.SeenRefs.ToList();
        var missing = await db.Sales.AsTracking()
            .Where(s => s.DataSourceId == source.Id && s.ExternalRef != null && !seen.Contains(s.ExternalRef)
                        && (s.Status == SaleStatus.Published || s.Status == SaleStatus.PendingReview))
            .ToListAsync(ct);
        foreach (var sale in missing)
        {
            sale.ChangeStatus(SaleStatus.Expired, now);
        }
        state.Expired = missing.Count;
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    private async Task FinishAsync(Guid dataSourceId, RunState state, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var run = await db.ImportRuns.AsTracking().SingleAsync(r => r.Id == state.RunId, ct);
        run.FinishedAt = now;
        run.Status = state.FatalCode is not null ? ImportRunStatus.Failed
            : state.Failed > 0 ? ImportRunStatus.Partial
            : ImportRunStatus.Succeeded;
        run.ItemsSeen = state.Seen;
        run.ItemsCreated = state.Created;
        run.ItemsUpdated = state.Updated;
        run.ItemsUnchanged = state.Unchanged;
        run.ItemsDuplicate = state.Duplicate;
        run.ItemsSkipped = state.Skipped;
        run.ItemsFailed = state.Failed;
        run.SalesExpired = state.Expired;
        run.Message = state.FatalMessage is { } m ? Truncate(m, 2000) : null;
        if (state.FatalCode is { } code)
        {
            db.ImportErrors.Add(new ImportError
            {
                ImportRunId = run.Id, Code = code, Message = Truncate(state.FatalMessage ?? code, 2000), At = now,
            });
        }

        var source = await db.DataSources.AsTracking().FirstOrDefaultAsync(s => s.Id == dataSourceId, ct);
        if (source is not null)
        {
            source.LastRunAt = now;
            if (state.FatalCode is null)
            {
                source.LastSuccessAt = now;
            }
        }
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    private sealed class RunState(Guid runId)
    {
        public Guid RunId { get; } = runId;
        public HashSet<string> SeenRefs { get; } = new(StringComparer.Ordinal);
        public int Seen { get; set; }
        public int Created { get; private set; }
        public int Updated { get; private set; }
        public int Unchanged { get; private set; }
        public int Duplicate { get; private set; }
        public int Skipped { get; private set; }
        public int Failed { get; private set; }
        public int Expired { get; set; }
        public string? FatalCode { get; private set; }
        public string? FatalMessage { get; private set; }

        public void Fail(string code, string message)
        {
            FatalCode = code;
            FatalMessage = message;
        }

        public void Count(ImportItemOutcome outcome)
        {
            switch (outcome)
            {
                case ImportItemOutcome.Created: Created++; break;
                case ImportItemOutcome.Updated: Updated++; break;
                case ImportItemOutcome.Unchanged: Unchanged++; break;
                case ImportItemOutcome.Duplicate: Duplicate++; break;
                case ImportItemOutcome.Skipped: Skipped++; break;
                default: Failed++; break;
            }
        }
    }
}

/// <summary>An item the connector delivered cannot be used; recorded as a failed item, the run continues.</summary>
internal sealed class ItemProblemException(string message) : Exception(message);
