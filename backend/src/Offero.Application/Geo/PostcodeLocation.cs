namespace Offero.Application.Geo;

public sealed record PostcodeLocation(string Code, double Lat, double Lng);

public interface IPostcodeLookup
{
    /// <summary>Returns the centroid of a German postcode, or null if it cannot be resolved.</summary>
    Task<PostcodeLocation?> FindAsync(string code, CancellationToken cancellationToken);
}

/// <summary>The point a search is centred on and how it was determined.</summary>
/// <param name="Lat">Latitude (WGS 84).</param>
/// <param name="Lng">Longitude (WGS 84).</param>
/// <param name="RadiusKm">Null for a city-wide search.</param>
/// <param name="Source">"coordinates", "postcode" or "city".</param>
/// <param name="Label">Postcode or city name to show, if any.</param>
public sealed record SearchCenter(double Lat, double Lng, double? RadiusKm, string Source, string? Label);
