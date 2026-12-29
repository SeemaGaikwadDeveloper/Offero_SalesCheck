using Microsoft.EntityFrameworkCore;
using Offero.Application.Admin;
using Offero.Application.Common;
using Offero.Application.Notifications;
using Offero.Application.Security;
using Offero.Domain.Catalogue;
using Offero.Domain.Common;
using Offero.Domain.Sales;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Admin;

internal sealed class AdminSaleService(OfferoDbContext db, ICurrentUser user, TimeProvider time, IAlertTrigger alerts) : IAdminSaleService
{
    public async Task<PagedResult<AdminSaleListItem>> ListAsync(AdminSaleQuery query, CancellationToken ct)
    {
        var sales = db.Sales.AsNoTracking();
        if (EnumParsing.TryParse<SaleStatus>(query.Status, out var status))
        {
            sales = sales.Where(s => s.Status == status);
        }
        if (query.RetailerId is { } retailerId)
        {
            sales = sales.Where(s => s.RetailerId == retailerId);
        }
        if (query.IncludeSample == false)
        {
            sales = sales.Where(s => !s.IsSample);
        }
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var pattern = $"%{query.Q.Trim()}%";
            sales = sales.Where(s => EF.Functions.ILike(s.Title, pattern) || EF.Functions.ILike(s.Retailer.Name, pattern));
        }

        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? 25;
        var total = await sales.CountAsync(ct);
        var items = await sales
            .OrderByDescending(s => s.UpdatedAt).ThenBy(s => s.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(s => new AdminSaleListItem(
                s.Id, s.Title, s.RetailerId, s.Retailer.Name, s.Status, s.SaleType, s.Channel, s.DiscountMaxPct,
                s.StartsAt, s.EndsAt, s.IsSample, s.UpdatedAt))
            .ToListAsync(ct);
        return new PagedResult<AdminSaleListItem>(items, page, pageSize, total);
    }

    public async Task<IReadOnlyList<SaleStatusCount>> CountByStatusAsync(CancellationToken ct)
    {
        var counts = await db.Sales.AsNoTracking()
            .GroupBy(s => s.Status)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync(ct);
        return Enum.GetValues<SaleStatus>()
            .Select(st => new SaleStatusCount(st, counts.FirstOrDefault(c => c.Key == st)?.Count ?? 0))
            .ToList();
    }

    public async Task<AdminSaleDetail> GetAsync(Guid id, CancellationToken ct) =>
        ToDetail(await LoadAsync(id, tracking: false, ct));

    public async Task<AdminSaleDetail> CreateAsync(SaleInput input, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var sale = new Sale { CreatedBy = user.UserId };
        await ApplyAsync(sale, input, now, ct);
        db.Sales.Add(sale);
        await db.SaveChangesAsync(ct);
        return await GetAsync(sale.Id, ct);
    }

    public async Task<AdminSaleDetail> UpdateAsync(Guid id, SaleInput input, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var sale = await LoadAsync(id, tracking: true, ct);
        if (sale.Status is SaleStatus.Removed or SaleStatus.Expired)
        {
            throw new ConflictException($"A {EnumParsing.ToApiName(sale.Status)} sale cannot be edited.");
        }

        await ApplyAsync(sale, input, now, ct);
        if (sale.Status == SaleStatus.Published && !user.IsInRole(Roles.Admin))
        {
            sale.ChangeStatus(SaleStatus.PendingReview, now, user.UserId); // editors' changes are reviewed again
        }
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public Task<AdminSaleDetail> SubmitAsync(Guid id, CancellationToken ct) => TransitionAsync(id, sale =>
    {
        var now = time.GetUtcNow();
        if (sale.Status == SaleStatus.Rejected)
        {
            sale.ChangeStatus(SaleStatus.Draft, now, user.UserId);
        }
        Ensure(sale, SaleStatus.PendingReview, "submitted for review");
        sale.ChangeStatus(SaleStatus.PendingReview, now, user.UserId);
    }, ct);

    public async Task<AdminSaleDetail> ApproveAsync(Guid id, CancellationToken ct)
    {
        var approved = await ApproveCoreAsync(id, ct);
        alerts.SalesMayHaveChanged(); // tell followers now rather than at the next scheduled run
        return approved;
    }

    private Task<AdminSaleDetail> ApproveCoreAsync(Guid id, CancellationToken ct) => TransitionAsync(id, sale =>
    {
        var now = time.GetUtcNow();
        if (sale.Status != SaleStatus.PendingReview)
        {
            throw new ConflictException("Only sales waiting for review can be approved.");
        }
        if (sale.EndsAt is { } end && end <= now)
        {
            throw new ConflictException("This sale has already ended and cannot be published.");
        }
        sale.ChangeStatus(SaleStatus.Published, now, user.UserId);
    }, ct);

    public Task<AdminSaleDetail> RejectAsync(Guid id, RejectInput input, CancellationToken ct) => TransitionAsync(id, sale =>
    {
        if (sale.Status != SaleStatus.PendingReview)
        {
            throw new ConflictException("Only sales waiting for review can be rejected.");
        }
        sale.ChangeStatus(SaleStatus.Rejected, time.GetUtcNow(), user.UserId, input.Note.Trim());
    }, ct);

    public Task<AdminSaleDetail> UnpublishAsync(Guid id, CancellationToken ct) => TransitionAsync(id, sale =>
    {
        if (sale.Status != SaleStatus.Published)
        {
            throw new ConflictException("Only published sales can be unpublished.");
        }
        sale.ChangeStatus(SaleStatus.Draft, time.GetUtcNow(), user.UserId);
    }, ct);

    public Task<AdminSaleDetail> RemoveAsync(Guid id, CancellationToken ct) => TransitionAsync(id, sale =>
    {
        Ensure(sale, SaleStatus.Removed, "removed");
        sale.ChangeStatus(SaleStatus.Removed, time.GetUtcNow(), user.UserId);
    }, ct);

    // ------------------------------------------------------------------ helpers

    private async Task<AdminSaleDetail> TransitionAsync(Guid id, Action<Sale> change, CancellationToken ct)
    {
        var sale = await LoadAsync(id, tracking: true, ct);
        change(sale);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    private static void Ensure(Sale sale, SaleStatus to, string verb)
    {
        if (!SaleStatusTransitions.CanTransition(sale.Status, to))
        {
            throw new ConflictException($"A {EnumParsing.ToApiName(sale.Status)} sale cannot be {verb}.");
        }
    }

    private async Task<Sale> LoadAsync(Guid id, bool tracking, CancellationToken ct)
    {
        var query = db.Sales
            .Include(s => s.Translations)
            .Include(s => s.Stores)
            .Include(s => s.Brands)
            .Include(s => s.Categories)
            .AsSplitQuery();
        // The retailer navigation is only loaded read-only: when editing, RetailerId may change.
        query = tracking ? query.AsTracking() : query.AsNoTracking().Include(s => s.Retailer);
        return await query.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Sale", id);
    }

    private async Task ApplyAsync(Sale sale, SaleInput input, DateTimeOffset now, CancellationToken ct)
    {
        var retailer = await db.Retailers.AsNoTracking().Where(r => r.Id == input.RetailerId)
                           .Select(r => new { r.Id, r.Slug }).FirstOrDefaultAsync(ct)
                       ?? throw new RequestValidationException("retailerId", "Retailer does not exist.");

        var appliesToAll = input.AppliesToAllStores || input.Channel == SaleChannel.Online;
        List<Guid> storeIds = appliesToAll ? [] : (input.StoreIds ?? []).Distinct().ToList();
        var stores = await db.Stores.AsTracking().Where(s => storeIds.Contains(s.Id)).ToListAsync(ct);
        if (stores.Count != storeIds.Count || stores.Any(s => s.RetailerId != retailer.Id))
        {
            throw new RequestValidationException("storeIds", "Stores must exist and belong to the selected retailer.");
        }

        var brandIds = (input.BrandIds ?? []).Distinct().ToList();
        var brands = await db.Brands.AsTracking().Where(b => brandIds.Contains(b.Id)).ToListAsync(ct);
        if (brands.Count != brandIds.Count)
        {
            throw new RequestValidationException("brandIds", "One or more brands do not exist.");
        }

        var categoryIds = (input.CategoryIds ?? []).Distinct().ToList();
        var categories = await db.Categories.AsTracking().Where(c => categoryIds.Contains(c.Id)).ToListAsync(ct);
        if (categories.Count != categoryIds.Count)
        {
            throw new RequestValidationException("categoryIds", "One or more categories do not exist.");
        }

        var title = input.Title.Trim();
        var startsAt = input.StartsAt.ToUniversalTime();
        var fingerprint = SaleFingerprint.Compute(retailer.Slug, title, input.SaleType, startsAt);
        if (await db.Sales.AnyAsync(s => s.Fingerprint == fingerprint && s.Id != sale.Id && s.Status != SaleStatus.Removed, ct))
        {
            throw new RequestValidationException("title",
                "A sale with the same retailer, title, type and start day already exists.");
        }

        sale.RetailerId = retailer.Id;
        sale.Title = title;
        sale.Description = AdminCatalogueService.Blank(input.Description);
        sale.Language = input.Language.ToLowerInvariant();
        sale.SaleType = input.SaleType;
        sale.Channel = input.Channel;
        sale.SetDiscount(input.DiscountMinPct, input.DiscountMaxPct, input.DiscountText);
        sale.StartsAt = startsAt;
        sale.EndsAt = input.EndsAt?.ToUniversalTime();
        sale.AppliesToAllStores = appliesToAll;
        sale.SourceUrl = input.SourceUrl.Trim();
        sale.Fingerprint = fingerprint;
        sale.LastCheckedAt = now; // entered or edited by a person who checked the source just now

        AdminCatalogueService.SyncCollection(sale.Stores, stores);
        AdminCatalogueService.SyncCollection(sale.Brands, brands);
        AdminCatalogueService.SyncCollection(sale.Categories, categories);
        SyncTranslations(sale, input.Translations ?? []);
    }

    private static void SyncTranslations(Sale sale, IReadOnlyList<SaleTranslationInput> desired)
    {
        var byLocale = desired.ToDictionary(t => t.Locale.ToLowerInvariant());
        foreach (var existing in sale.Translations.ToList())
        {
            if (byLocale.TryGetValue(existing.Locale, out var update))
            {
                existing.Title = update.Title.Trim();
                existing.Description = AdminCatalogueService.Blank(update.Description);
                byLocale.Remove(existing.Locale);
            }
            else
            {
                sale.Translations.Remove(existing);
            }
        }
        foreach (var (locale, t) in byLocale)
        {
            sale.Translations.Add(new SaleTranslation
            {
                SaleId = sale.Id, Locale = locale, Title = t.Title.Trim(), Description = AdminCatalogueService.Blank(t.Description),
            });
        }
    }

    private AdminSaleDetail ToDetail(Sale s) => new(
        s.Id, s.RetailerId, s.Retailer.Name, s.Title, s.Description, s.Language,
        s.Translations.OrderBy(t => t.Locale).Select(t => new SaleTranslationInput(t.Locale, t.Title, t.Description)).ToList(),
        s.SaleType, s.Channel, s.DiscountMinPct, s.DiscountMaxPct, s.DiscountText, s.StartsAt, s.EndsAt, s.AppliesToAllStores,
        s.Stores.Select(x => x.Id).ToList(), s.Brands.Select(x => x.Id).ToList(), s.Categories.Select(x => x.Id).ToList(),
        s.SourceUrl, s.Status, s.ReviewNote, s.IsVisibleAt(time.GetUtcNow()), s.IsSample, s.DataSourceId,
        s.LastCheckedAt, s.PublishedAt, s.CreatedAt, s.UpdatedAt);
}
