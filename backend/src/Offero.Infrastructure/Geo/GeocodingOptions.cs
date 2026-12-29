namespace Offero.Infrastructure.Geo;

/// <summary>
/// Postcode geocoding via OpenStreetMap Nominatim (results cached in the postcodes table).
/// The public Nominatim service allows max. 1 request/second and requires an identifying
/// User-Agent; production must use an own instance or a commercial provider.
/// </summary>
public sealed class GeocodingOptions
{
    public const string SectionName = "Geocoding";

    public bool NominatimEnabled { get; set; }

    public string NominatimBaseUrl { get; set; } = "https://nominatim.openstreetmap.org/";

    public string UserAgent { get; set; } = "Offero/0.1 (local development)";

    /// <summary>Optional contact e-mail sent with requests, as the usage policy recommends.</summary>
    public string? ContactEmail { get; set; }
}
