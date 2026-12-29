using NetTopologySuite.Geometries;
using Offero.Domain.Common;

namespace Offero.Domain.Geography;

public sealed class City : Entity
{
    public string Name { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public string State { get; set; } = string.Empty;

    public string CountryCode { get; set; } = "DE";

    public Point Centroid { get; set; } = null!;

    /// <summary>Only active cities are browsable. The MVP activates Berlin only.</summary>
    public bool IsActive { get; set; }
}
