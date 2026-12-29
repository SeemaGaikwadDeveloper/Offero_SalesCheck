using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Offero.Application.Common;
using Offero.Application.Imports;
using Offero.Application.Security;
using Offero.Connectors;
using Offero.Connectors.Abstractions;
using Offero.Domain.Imports;
using Offero.Infrastructure.Admin;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Imports;

internal sealed class DataSourceService(
    OfferoDbContext db,
    IConnectorRegistry connectors,
    IImportScheduler scheduler,
    ICurrentUser user,
    TimeProvider time) : IDataSourceService
{
    public IReadOnlyList<ConnectorInfo> ListConnectors() =>
        connectors.All
            .OrderBy(c => c.Type, StringComparer.Ordinal)
            .Select(c => new ConnectorInfo(
                c.Type, c.DisplayName, CapabilityNames(c.Capabilities),
                ParseJson(c.ConfigurationSchemaJson), ParseJson(c.ExampleConfigurationJson)))
            .ToList();

    public async Task<IReadOnlyList<DataSourceListItem>> ListAsync(CancellationToken ct) =>
        await db.DataSources.AsNoTracking()
            .OrderBy(s => s.Name).ThenBy(s => s.Id)
            .Select(s => new DataSourceListItem(
                s.Id, s.Name, s.ConnectorType, s.RetailerId, s.Retailer.Name, s.IsEnabled, s.AutoPublish, s.ScheduleCron,
                s.IsSample, s.TermsReviewedAt, s.LastRunAt, s.LastSuccessAt,
                db.ImportRuns.Where(r => r.DataSourceId == s.Id).OrderByDescending(r => r.StartedAt)
                    .Select(r => (ImportRunStatus?)r.Status).FirstOrDefault()))
            .ToListAsync(ct);

    public async Task<DataSourceDetail> GetAsync(Guid id, CancellationToken ct)
    {
        var row = await db.DataSources.AsNoTracking()
                      .Where(s => s.Id == id)
                      .Select(s => new
                      {
                          Source = s,
                          RetailerName = s.Retailer.Name,
                          ReviewerEmail = db.Users.Where(u => u.Id == s.TermsReviewedBy).Select(u => u.Email).FirstOrDefault(),
                      })
                      .FirstOrDefaultAsync(ct)
                  ?? throw new NotFoundException("Data source", id);
        var s = row.Source;
        var connector = connectors.Find(s.ConnectorType);
        var complianceOk = connector is not null
                           && (!connector.Capabilities.HasFlag(ConnectorCapabilities.RequiresTermsReview) || s.TermsReviewedAt is not null);
        return new DataSourceDetail(
            s.Id, s.Name, s.ConnectorType, s.RetailerId, row.RetailerName, ParseJson(s.Configuration), s.ScheduleCron, s.IsEnabled,
            s.AutoPublish, s.ExpireWhenMissing, s.TermsReviewedAt, row.ReviewerEmail, s.TermsNotes, complianceOk, s.IsSample,
            s.LastRunAt, s.LastSuccessAt, s.CreatedAt, s.UpdatedAt);
    }

    public async Task<DataSourceDetail> CreateAsync(DataSourceInput input, CancellationToken ct)
    {
        var source = new DataSource();
        await ApplyAsync(source, input, ct);
        db.DataSources.Add(source);
        await db.SaveChangesAsync(ct);
        await scheduler.SyncAsync(ct);
        return await GetAsync(source.Id, ct);
    }

    public async Task<DataSourceDetail> UpdateAsync(Guid id, DataSourceInput input, CancellationToken ct)
    {
        var source = await db.DataSources.AsTracking().FirstOrDefaultAsync(s => s.Id == id, ct)
                     ?? throw new NotFoundException("Data source", id);
        await ApplyAsync(source, input, ct);
        await db.SaveChangesAsync(ct);
        await scheduler.SyncAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var source = await db.DataSources.AsTracking().FirstOrDefaultAsync(s => s.Id == id, ct)
                     ?? throw new NotFoundException("Data source", id);
        db.DataSources.Remove(source); // runs cascade; imported sales stay (data_source_id becomes null)
        await db.SaveChangesAsync(ct);
        await scheduler.SyncAsync(ct);
    }

    private async Task ApplyAsync(DataSource source, DataSourceInput input, CancellationToken ct)
    {
        var connector = connectors.Find(input.ConnectorType.Trim())
                        ?? throw new RequestValidationException("connectorType", "Unknown connector type.");
        if (!await db.Retailers.AnyAsync(r => r.Id == input.RetailerId, ct))
        {
            throw new RequestValidationException("retailerId", "Retailer does not exist.");
        }
        var problems = connector.ValidateConfiguration(input.Configuration);
        if (problems.Count > 0)
        {
            throw new RequestValidationException("configuration", string.Join(" ", problems));
        }

        var needsReview = connector.Capabilities.HasFlag(ConnectorCapabilities.RequiresTermsReview);
        if (input.IsEnabled && needsReview && !input.TermsReviewed)
        {
            throw new RequestValidationException("termsReviewed",
                "Confirm that the source's terms of use allow this import before enabling it.");
        }
        if (input.TermsReviewed && string.IsNullOrWhiteSpace(input.TermsNotes) && needsReview && source.TermsReviewedAt is null)
        {
            throw new RequestValidationException("termsNotes", "Note what you checked (programme terms, robots.txt, contact) when recording the review.");
        }

        source.Name = input.Name.Trim();
        source.ConnectorType = connector.Type;
        source.RetailerId = input.RetailerId;
        source.Configuration = input.Configuration.GetRawText();
        source.ScheduleCron = AdminCatalogueService.Blank(input.ScheduleCron);
        source.IsEnabled = input.IsEnabled;
        source.AutoPublish = input.AutoPublish;
        source.ExpireWhenMissing = input.ExpireWhenMissing;
        source.TermsNotes = AdminCatalogueService.Blank(input.TermsNotes);
        if (input.TermsReviewed && source.TermsReviewedAt is null)
        {
            source.TermsReviewedAt = time.GetUtcNow();
            source.TermsReviewedBy = user.UserId;
        }
        else if (!input.TermsReviewed)
        {
            source.TermsReviewedAt = null;
            source.TermsReviewedBy = null;
        }
    }

    private static IReadOnlyList<string> CapabilityNames(ConnectorCapabilities capabilities) =>
        Enum.GetValues<ConnectorCapabilities>()
            .Where(c => c != ConnectorCapabilities.None && capabilities.HasFlag(c))
            .Select(c => EnumParsing.ToApiName(c))
            .ToList();

    private static JsonElement ParseJson(string json)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
        return document.RootElement.Clone();
    }
}
