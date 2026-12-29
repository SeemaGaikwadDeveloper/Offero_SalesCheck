using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using Offero.Application.Common;
using Offero.Application.Sales;
using Offero.Application.Stores;
using Offero.Domain.Catalogue;
using Offero.Domain.Common;
using Offero.Domain.Sales;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Queries;

internal sealed class SaleQueries(OfferoDbContext db, SearchCenterResolver centers, TimeProvider time) : ISaleQueries
{
    private const int MaxStoresOnDetail = 50;
    private const int MaxFacetValues = 30;

    public async Task<SaleSearchResult> SearchAsync(SaleSearchQuery query, string locale, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var center = await centers.ResolveAsync(query, cancellationToken);
        var point = center.Point;

        // Stores that count as "near": inside the radius, or anywhere in the city for city-wide searches.
        var nearStores = db.Stores.Where(st => st.Status == StoreStatus.Active && st.Retailer.Status == RetailerStatus.Active);
        nearStores = center.RadiusMeters is { } radius
            ? nearStores.Where(st => st.Location.IsWithinDistance(point, radius))
            : nearStores.Where(st => st.CityId == center.CityId);
        var nearStoreIds = nearStores.Select(st => st.Id);

        var sales = Visible(now).Where(s => s.Retailer.Status == RetailerStatus.Active);

        // --- location / channel
        var channel = query.ParsedChannel();
        var includeOnline = query.IncludeOnline ?? true;
        Expression<Func<Sale, bool>> hasNearStore = s =>
            (s.AppliesToAllStores && nearStores.Any(st => st.RetailerId == s.RetailerId))
            || (!s.AppliesToAllStores && s.Stores.Any(st => nearStoreIds.Contains(st.Id)));

        if (channel == SaleChannel.Online)
        {
            sales = sales.Where(s => (s.Channel == SaleChannel.Online || s.Channel == SaleChannel.Both) && s.Retailer.ShipsToDe);
        }
        else if (channel == SaleChannel.InStore || !includeOnline)
        {
            sales = sales.Where(s => s.Channel == SaleChannel.InStore || s.Channel == SaleChannel.Both).Where(hasNearStore);
        }
        else
        {
            sales = sales.Where(s =>
                ((s.Channel == SaleChannel.Online || s.Channel == SaleChannel.Both) && s.Retailer.ShipsToDe)
                || ((s.Channel == SaleChannel.InStore || s.Channel == SaleChannel.Both)
                    && ((s.AppliesToAllStores && nearStores.Any(st => st.RetailerId == s.RetailerId))
                        || (!s.AppliesToAllStores && s.Stores.Any(st => nearStoreIds.Contains(st.Id))))));
        }

        // --- attribute filters
        var saleTypes = query.ParsedSaleTypes().ToList();
        if (saleTypes.Count > 0)
        {
            sales = sales.Where(s => saleTypes.Contains(s.SaleType));
        }
        // Lists (not arrays) so Contains binds to List<T>.Contains in the expression tree.
        if (query.RetailerIds is { Length: > 0 })
        {
            var retailerIds = query.RetailerIds.ToList();
            sales = sales.Where(s => retailerIds.Contains(s.RetailerId));
        }
        if (query.BrandIds is { Length: > 0 })
        {
            var brandIds = query.BrandIds.ToList();
            sales = sales.Where(s => s.Brands.Any(b => brandIds.Contains(b.Id)));
        }
        if (query.CategoryIds is { Length: > 0 })
        {
            var categoryIds = query.CategoryIds.ToList();
            sales = sales.Where(s => s.Categories.Any(c => categoryIds.Contains(c.Id)));
        }
        if (query.MinDiscount is { } minDiscount)
        {
            sales = sales.Where(s => s.DiscountMaxPct >= minDiscount);
        }
        if (query.EndsBefore is { } endsBefore)
        {
            var endsBeforeUtc = endsBefore.ToUniversalTime();
            sales = sales.Where(s => s.EndsAt != null && s.EndsAt <= endsBeforeUtc);
        }
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var pattern = $"%{EscapeLike(query.Q.Trim())}%";
            sales = sales.Where(s =>
                EF.Functions.ILike(s.Title, pattern, "\\")
                || EF.Functions.ILike(s.Retailer.Name, pattern, "\\")
                || s.Brands.Any(b => EF.Functions.ILike(b.Name, pattern, "\\"))
                || s.Translations.Any(t => EF.Functions.ILike(t.Title, pattern, "\\")));
        }

        var total = await sales.CountAsync(cancellationToken);
        var facets = await FacetsAsync(sales, locale, cancellationToken);

        // --- projection, sorting, paging
        var rows = sales.Select(s => new SaleRow
        {
            Id = s.Id,
            Title = s.Translations.Where(t => t.Locale == locale).Select(t => t.Title).FirstOrDefault() ?? s.Title,
            RetailerId = s.RetailerId,
            RetailerName = s.Retailer.Name,
            RetailerSlug = s.Retailer.Slug,
            RetailerLogoUrl = s.Retailer.LogoUrl,
            SaleType = s.SaleType,
            Channel = s.Channel,
            DiscountMinPct = s.DiscountMinPct,
            DiscountMaxPct = s.DiscountMaxPct,
            DiscountText = s.DiscountText,
            StartsAt = s.StartsAt,
            EndsAt = s.EndsAt,
            PublishedAt = s.PublishedAt,
            LastCheckedAt = s.LastCheckedAt,
            IsSample = s.IsSample,
            DistanceMeters = s.Channel == SaleChannel.Online
                ? null
                : s.AppliesToAllStores
                    ? nearStores.Where(st => st.RetailerId == s.RetailerId).Min(st => (double?)st.Location.Distance(point))
                    : s.Stores.Where(st => nearStoreIds.Contains(st.Id)).Min(st => (double?)st.Location.Distance(point)),
        });

        rows = query.ParsedSort() switch
        {
            SaleSort.Discount => rows.OrderByDescending(r => r.DiscountMaxPct ?? -1).ThenBy(r => r.EndsAt == null).ThenBy(r => r.EndsAt).ThenBy(r => r.Id),
            SaleSort.Newest => rows.OrderByDescending(r => r.PublishedAt).ThenBy(r => r.Id),
            SaleSort.Distance => rows.OrderBy(r => r.DistanceMeters == null).ThenBy(r => r.DistanceMeters).ThenBy(r => r.EndsAt == null).ThenBy(r => r.EndsAt).ThenBy(r => r.Id),
            _ => rows.OrderBy(r => r.EndsAt == null).ThenBy(r => r.EndsAt).ThenBy(r => r.Id),
        };

        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? SaleSearchQuery.DefaultPageSize;
        var pageRows = await rows.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var items = await ToListItemsAsync(pageRows, locale, cancellationToken);

        return new SaleSearchResult(items, page, pageSize, total, center.Dto, facets);
    }

    public async Task<SaleDetail?> GetByIdAsync(Guid id, string locale, double? lat, double? lng, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var sale = await Visible(now)
            .Where(s => s.Id == id && s.Retailer.Status == RetailerStatus.Active)
            .Select(s => new
            {
                s.Id,
                Title = s.Translations.Where(t => t.Locale == locale).Select(t => t.Title).FirstOrDefault() ?? s.Title,
                Description = s.Translations.Where(t => t.Locale == locale).Select(t => t.Description).FirstOrDefault() ?? s.Description,
                s.Language,
                s.RetailerId,
                RetailerName = s.Retailer.Name,
                RetailerSlug = s.Retailer.Slug,
                RetailerLogoUrl = s.Retailer.LogoUrl,
                s.SaleType,
                s.Channel,
                s.DiscountMinPct,
                s.DiscountMaxPct,
                s.DiscountText,
                s.StartsAt,
                s.EndsAt,
                s.AppliesToAllStores,
                s.SourceUrl,
                s.LastCheckedAt,
                s.PublishedAt,
                s.IsSample,
                Brands = s.Brands.OrderBy(b => b.Name).Select(b => new NamedRef(b.Id, b.Name, b.Slug)).ToList(),
                Categories = s.Categories.OrderBy(c => c.SortOrder).Select(c => new { c.Id, c.Slug, c.NameDe, c.NameEn }).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (sale is null)
        {
            return null;
        }

        IReadOnlyList<StoreSummary> stores = [];
        if (sale.Channel != SaleChannel.Online)
        {
            var storeQuery = sale.AppliesToAllStores
                ? db.Stores.Where(st => st.RetailerId == sale.RetailerId)
                : db.Sales.Where(s => s.Id == id).SelectMany(s => s.Stores);
            storeQuery = storeQuery.AsNoTracking().Where(st => st.Status == StoreStatus.Active);
            var from = lat is { } la && lng is { } ln ? GeoPoints.Create(la, ln) : null;
            stores = await StoreProjection.ToSummariesAsync(storeQuery, from, MaxStoresOnDetail, cancellationToken);
        }

        return new SaleDetail(
            sale.Id, sale.Title, sale.Description, sale.Language,
            new RetailerRef(sale.RetailerId, sale.RetailerName, sale.RetailerSlug, sale.RetailerLogoUrl),
            sale.SaleType, sale.Channel, sale.DiscountMinPct, sale.DiscountMaxPct, sale.DiscountText,
            sale.StartsAt, sale.EndsAt, sale.AppliesToAllStores, sale.SourceUrl, sale.LastCheckedAt, sale.PublishedAt,
            sale.IsSample, sale.Brands,
            sale.Categories.Select(c => new CategoryRef(c.Id, c.Slug, locale == Locales.English ? c.NameEn : c.NameDe)).ToList(),
            stores);
    }

    public async Task<IReadOnlyList<SaleListItem>> ListForStoreAsync(Guid storeId, string locale, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var store = await db.Stores.AsNoTracking()
            .Where(st => st.Id == storeId)
            .Select(st => new { st.RetailerId })
            .FirstOrDefaultAsync(cancellationToken);
        if (store is null)
        {
            return [];
        }

        var rows = await Visible(now)
            .Where(s => s.Retailer.Status == RetailerStatus.Active
                        && (s.Channel == SaleChannel.InStore || s.Channel == SaleChannel.Both)
                        && ((s.AppliesToAllStores && s.RetailerId == store.RetailerId) || s.Stores.Any(st => st.Id == storeId)))
            .OrderBy(s => s.EndsAt == null).ThenBy(s => s.EndsAt).ThenBy(s => s.Id)
            .Take(100)
            .Select(s => new SaleRow
            {
                Id = s.Id,
                Title = s.Translations.Where(t => t.Locale == locale).Select(t => t.Title).FirstOrDefault() ?? s.Title,
                RetailerId = s.RetailerId,
                RetailerName = s.Retailer.Name,
                RetailerSlug = s.Retailer.Slug,
                RetailerLogoUrl = s.Retailer.LogoUrl,
                SaleType = s.SaleType,
                Channel = s.Channel,
                DiscountMinPct = s.DiscountMinPct,
                DiscountMaxPct = s.DiscountMaxPct,
                DiscountText = s.DiscountText,
                StartsAt = s.StartsAt,
                EndsAt = s.EndsAt,
                PublishedAt = s.PublishedAt,
                LastCheckedAt = s.LastCheckedAt,
                IsSample = s.IsSample,
                DistanceMeters = null,
            })
            .ToListAsync(cancellationToken);

        return await ToListItemsAsync(rows, locale, cancellationToken);
    }

    // ------------------------------------------------------------------ helpers

    private IQueryable<Sale> Visible(DateTimeOffset now) =>
        db.Sales.AsNoTracking().Where(s =>
            s.Status == SaleStatus.Published && s.StartsAt <= now && (s.EndsAt == null || s.EndsAt > now));

    private async Task<IReadOnlyList<SaleListItem>> ToListItemsAsync(List<SaleRow> rows, string locale, CancellationToken ct)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var ids = rows.Select(r => r.Id).ToList();
        var brands = await db.Sales.AsNoTracking().Where(s => ids.Contains(s.Id))
            .SelectMany(s => s.Brands.Select(b => new { SaleId = s.Id, b.Id, b.Name, b.Slug }))
            .ToListAsync(ct);
        var categories = await db.Sales.AsNoTracking().Where(s => ids.Contains(s.Id))
            .SelectMany(s => s.Categories.Select(c => new { SaleId = s.Id, c.Id, c.Slug, c.NameDe, c.NameEn, c.SortOrder }))
            .ToListAsync(ct);

        var brandsBySale = brands.ToLookup(b => b.SaleId);
        var categoriesBySale = categories.ToLookup(c => c.SaleId);

        return rows.Select(r => new SaleListItem(
            r.Id, r.Title, new RetailerRef(r.RetailerId, r.RetailerName, r.RetailerSlug, r.RetailerLogoUrl),
            r.SaleType, r.Channel, r.DiscountMinPct, r.DiscountMaxPct, r.DiscountText, r.StartsAt, r.EndsAt,
            r.DistanceMeters is { } d ? Math.Round(d) : null, r.LastCheckedAt, r.IsSample,
            brandsBySale[r.Id].OrderBy(b => b.Name).Select(b => new NamedRef(b.Id, b.Name, b.Slug)).ToList(),
            categoriesBySale[r.Id].OrderBy(c => c.SortOrder)
                .Select(c => new CategoryRef(c.Id, c.Slug, locale == Locales.English ? c.NameEn : c.NameDe)).ToList()))
            .ToList();
    }

    private static async Task<SaleFacets> FacetsAsync(IQueryable<Sale> sales, string locale, CancellationToken ct)
    {
        var types = await sales.GroupBy(s => s.SaleType)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var channels = await sales.GroupBy(s => s.Channel)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var retailers = await sales.GroupBy(s => new { s.RetailerId, s.Retailer.Name })
            .Select(g => new { g.Key.RetailerId, g.Key.Name, Count = g.Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Name).Take(MaxFacetValues).ToListAsync(ct);
        var brands = await sales.SelectMany(s => s.Brands)
            .GroupBy(b => new { b.Id, b.Name })
            .Select(g => new { g.Key.Id, g.Key.Name, Count = g.Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Name).Take(MaxFacetValues).ToListAsync(ct);
        var categories = await sales.SelectMany(s => s.Categories)
            .GroupBy(c => new { c.Id, c.NameDe, c.NameEn, c.SortOrder })
            .Select(g => new { g.Key.Id, g.Key.NameDe, g.Key.NameEn, g.Key.SortOrder, Count = g.Count() })
            .ToListAsync(ct);

        return new SaleFacets(
            types.OrderBy(t => t.Key).Select(t => new FacetCount(EnumParsing.ToApiName(t.Key), EnumParsing.ToApiName(t.Key), t.Count)).ToList(),
            channels.OrderBy(c => c.Key).Select(c => new FacetCount(EnumParsing.ToApiName(c.Key), EnumParsing.ToApiName(c.Key), c.Count)).ToList(),
            retailers.Select(r => new FacetCount(r.RetailerId.ToString(), r.Name, r.Count)).ToList(),
            brands.Select(b => new FacetCount(b.Id.ToString(), b.Name, b.Count)).ToList(),
            categories.OrderBy(c => c.SortOrder)
                .Select(c => new FacetCount(c.Id.ToString(), locale == Locales.English ? c.NameEn : c.NameDe, c.Count)).ToList());
    }

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
             .Replace("%", "\\%", StringComparison.Ordinal)
             .Replace("_", "\\_", StringComparison.Ordinal);

    /// <summary>Flat row so sorting/paging happen in SQL on computed columns (e.g. distance).</summary>
    private sealed class SaleRow
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public Guid RetailerId { get; set; }
        public string RetailerName { get; set; } = string.Empty;
        public string RetailerSlug { get; set; } = string.Empty;
        public string? RetailerLogoUrl { get; set; }
        public SaleType SaleType { get; set; }
        public SaleChannel Channel { get; set; }
        public int? DiscountMinPct { get; set; }
        public int? DiscountMaxPct { get; set; }
        public string? DiscountText { get; set; }
        public DateTimeOffset StartsAt { get; set; }
        public DateTimeOffset? EndsAt { get; set; }
        public DateTimeOffset? PublishedAt { get; set; }
        public DateTimeOffset LastCheckedAt { get; set; }
        public bool IsSample { get; set; }
        public double? DistanceMeters { get; set; }
    }
}
