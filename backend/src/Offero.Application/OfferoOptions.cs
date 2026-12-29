using System.ComponentModel.DataAnnotations;

namespace Offero.Application;

/// <summary>Product-level settings, bound from the "Offero" configuration section.</summary>
public sealed class OfferoOptions
{
    public const string SectionName = "Offero";

    [Required, MinLength(1)]
    public string BrandName { get; set; } = "Offero";

    /// <summary>City shown by default. The MVP is Berlin only.</summary>
    [Required, RegularExpression("^[a-z0-9-]+$")]
    public string DefaultCitySlug { get; set; } = "berlin";

    /// <summary>
    /// Development only: replace all sample rows with the fictional Berlin sample set on start-up.
    /// Ignored (and sample rows refused) in Production.
    /// </summary>
    public bool SeedSampleData { get; set; }
}
