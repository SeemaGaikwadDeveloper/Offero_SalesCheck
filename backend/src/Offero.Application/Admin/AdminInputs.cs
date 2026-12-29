using Offero.Domain.Catalogue;
using Offero.Domain.Sales;

namespace Offero.Application.Admin;

public sealed record RetailerInput(
    string Name,
    string Slug,
    string? WebsiteUrl,
    string? LogoUrl,
    string? Description,
    bool ShipsToDe,
    RetailerStatus Status,
    Guid[]? BrandIds);

public sealed record BrandInput(string Name, string Slug, string? WebsiteUrl);

/// <summary>Create/update a store. Leave <c>Lat</c>/<c>Lng</c> empty to geocode the address.</summary>
public sealed record StoreInput(
    Guid RetailerId,
    string Name,
    string Street,
    string? HouseNumber,
    string Postcode,
    string? CitySlug,
    double? Lat,
    double? Lng,
    string? Phone,
    StoreStatus Status);

public sealed record SaleTranslationInput(string Locale, string Title, string? Description);

public sealed record SaleInput(
    Guid RetailerId,
    string Title,
    string? Description,
    string Language,
    SaleTranslationInput[]? Translations,
    SaleType SaleType,
    SaleChannel Channel,
    int? DiscountMinPct,
    int? DiscountMaxPct,
    string? DiscountText,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    bool AppliesToAllStores,
    Guid[]? StoreIds,
    Guid[]? BrandIds,
    Guid[]? CategoryIds,
    string SourceUrl);

public sealed record RejectInput(string Note);

public sealed record AddressInput(string Street, string? HouseNumber, string Postcode, string? City);

public sealed class AdminSaleQuery
{
    /// <summary>draft, pendingReview, published, rejected, expired, removed.</summary>
    public string? Status { get; set; }
    public Guid? RetailerId { get; set; }
    public string? Q { get; set; }
    public bool? IncludeSample { get; set; }
    public int? Page { get; set; }
    public int? PageSize { get; set; }
}
