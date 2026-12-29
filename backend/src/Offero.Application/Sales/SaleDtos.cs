using Offero.Application.Common;
using Offero.Application.Geo;
using Offero.Application.Stores;
using Offero.Domain.Sales;

namespace Offero.Application.Sales;

public sealed record SaleListItem(
    Guid Id,
    string Title,
    RetailerRef Retailer,
    SaleType SaleType,
    SaleChannel Channel,
    int? DiscountMinPct,
    int? DiscountMaxPct,
    string? DiscountText,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    double? DistanceMeters,
    DateTimeOffset LastCheckedAt,
    bool IsSample,
    IReadOnlyList<NamedRef> Brands,
    IReadOnlyList<CategoryRef> Categories);

public sealed record SaleFacets(
    IReadOnlyList<FacetCount> SaleTypes,
    IReadOnlyList<FacetCount> Channels,
    IReadOnlyList<FacetCount> Retailers,
    IReadOnlyList<FacetCount> Brands,
    IReadOnlyList<FacetCount> Categories);

public sealed record SaleSearchResult(
    IReadOnlyList<SaleListItem> Items,
    int Page,
    int PageSize,
    int Total,
    SearchCenter Center,
    SaleFacets Facets);

public sealed record SaleDetail(
    Guid Id,
    string Title,
    string? Description,
    string Language,
    RetailerRef Retailer,
    SaleType SaleType,
    SaleChannel Channel,
    int? DiscountMinPct,
    int? DiscountMaxPct,
    string? DiscountText,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    bool AppliesToAllStores,
    string SourceUrl,
    DateTimeOffset LastCheckedAt,
    DateTimeOffset? PublishedAt,
    bool IsSample,
    IReadOnlyList<NamedRef> Brands,
    IReadOnlyList<CategoryRef> Categories,
    IReadOnlyList<StoreSummary> Stores);

public interface ISaleQueries
{
    Task<SaleSearchResult> SearchAsync(SaleSearchQuery query, string locale, CancellationToken cancellationToken);

    /// <summary>Null when the sale does not exist or is not currently visible.</summary>
    Task<SaleDetail?> GetByIdAsync(Guid id, string locale, double? lat, double? lng, CancellationToken cancellationToken);

    /// <summary>Visible in-store sales that apply to the given store.</summary>
    Task<IReadOnlyList<SaleListItem>> ListForStoreAsync(Guid storeId, string locale, CancellationToken cancellationToken);
}
