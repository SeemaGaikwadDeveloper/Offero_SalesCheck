using NetTopologySuite.Geometries;
using Offero.Domain.Common;

namespace Offero.Domain.Geography;

/// <summary>A German postcode (PLZ) centroid, cached from a geocoder or an import.</summary>
public sealed class Postcode : IHasTimestamps
{
    public const string SourceGeocoder = "nominatim";
    public const string SourceImport = "import";

    public string Code { get; set; } = string.Empty;

    public Guid? CityId { get; set; }

    public Point Centroid { get; set; } = null!;

    public string Source { get; set; } = SourceGeocoder;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
