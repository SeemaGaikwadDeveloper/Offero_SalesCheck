using Offero.Application.Common;
using Offero.Application.Geo;
using Offero.Domain.Sales;

namespace Offero.Application.Sales;

public enum SaleSort
{
    EndingSoon = 1,
    Discount = 2,
    Newest = 3,
    Distance = 4,
}

/// <summary>
/// Query-string parameters of GET /api/v1/sales. Location precedence:
/// lat+lng → postcode → city (default city, city-wide unless radiusKm is given).
/// Enum-like values are strings here and parsed after validation, so that bad values
/// produce a 400 with a field error instead of a binding failure.
/// </summary>
public sealed class SaleSearchQuery : ILocationQuery
{
    public string? City { get; set; }
    public string? Postcode { get; set; }
    public double? Lat { get; set; }
    public double? Lng { get; set; }
    public double? RadiusKm { get; set; }

    /// <summary>Free text: sale title, retailer or brand.</summary>
    public string? Q { get; set; }

    /// <summary>seasonal, midSeason, clearance, flash, other.</summary>
    public string[]? SaleTypes { get; set; }

    /// <summary>inStore or online; omitted or "both" = no channel filter.</summary>
    public string? Channel { get; set; }

    /// <summary>Include online sales that have no nearby store (default true).</summary>
    public bool? IncludeOnline { get; set; }

    public Guid[]? RetailerIds { get; set; }
    public Guid[]? BrandIds { get; set; }
    public Guid[]? CategoryIds { get; set; }

    /// <summary>Only sales with at least this maximum discount in percent.</summary>
    public int? MinDiscount { get; set; }

    /// <summary>Only sales ending on or before this instant.</summary>
    public DateTimeOffset? EndsBefore { get; set; }

    /// <summary>endingSoon (default), discount, newest, distance.</summary>
    public string? Sort { get; set; }

    public int? Page { get; set; }
    public int? PageSize { get; set; }

    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 50;

    public IReadOnlyList<SaleType> ParsedSaleTypes() =>
        (SaleTypes ?? []).Select(v => EnumParsing.TryParse<SaleType>(v, out var t) ? t : (SaleType?)null)
                         .OfType<SaleType>().Distinct().ToList();

    public SaleChannel? ParsedChannel() =>
        EnumParsing.TryParse<SaleChannel>(Channel, out var c) && c != SaleChannel.Both ? c : null;

    public SaleSort ParsedSort() =>
        EnumParsing.TryParse<SaleSort>(Sort, out var s) ? s : SaleSort.EndingSoon;
}
