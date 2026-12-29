using Offero.Application.Common;
using Offero.Domain.Catalogue;
using Offero.Domain.Sales;

namespace Offero.Application.Admin;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public sealed record AdminRetailer(
    Guid Id, string Name, string Slug, string? WebsiteUrl, string? LogoUrl, string? Description, bool ShipsToDe,
    RetailerStatus Status, bool IsSample, int StoreCount, int SaleCount, IReadOnlyList<NamedRef> Brands, DateTimeOffset UpdatedAt);

public sealed record AdminBrand(Guid Id, string Name, string Slug, string? WebsiteUrl, bool IsSample, DateTimeOffset UpdatedAt);

public sealed record AdminStore(
    Guid Id, Guid RetailerId, string RetailerName, string Name, string Street, string? HouseNumber, string Postcode,
    string CitySlug, string City, double Lat, double Lng, string? Phone, StoreStatus Status, bool IsSample, DateTimeOffset UpdatedAt);

public sealed record AdminSaleListItem(
    Guid Id, string Title, Guid RetailerId, string RetailerName, SaleStatus Status, SaleType SaleType, SaleChannel Channel,
    int? DiscountMaxPct, DateTimeOffset StartsAt, DateTimeOffset? EndsAt, bool IsSample, DateTimeOffset UpdatedAt);

public sealed record AdminSaleDetail(
    Guid Id,
    Guid RetailerId,
    string RetailerName,
    string Title,
    string? Description,
    string Language,
    IReadOnlyList<SaleTranslationInput> Translations,
    SaleType SaleType,
    SaleChannel Channel,
    int? DiscountMinPct,
    int? DiscountMaxPct,
    string? DiscountText,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    bool AppliesToAllStores,
    IReadOnlyList<Guid> StoreIds,
    IReadOnlyList<Guid> BrandIds,
    IReadOnlyList<Guid> CategoryIds,
    string SourceUrl,
    SaleStatus Status,
    string? ReviewNote,
    bool IsVisibleNow,
    bool IsSample,
    Guid? DataSourceId,
    DateTimeOffset LastCheckedAt,
    DateTimeOffset? PublishedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record SaleStatusCount(SaleStatus Status, int Count);

public sealed record AuditEntryDto(
    long Id, DateTimeOffset At, Guid? ActorUserId, string? ActorEmail, string Action, string EntityType, string EntityId, string? Changes);

public sealed record GeocodeResult(double Lat, double Lng, string? DisplayName);

public sealed class AuditLogQuery
{
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public int? Page { get; set; }
    public int? PageSize { get; set; }
}
