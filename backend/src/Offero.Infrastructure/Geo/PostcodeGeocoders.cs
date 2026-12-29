using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Offero.Infrastructure.Geo;

public interface IPostcodeGeocoder
{
    Task<(double Lat, double Lng)?> GeocodeAsync(string postcode, CancellationToken cancellationToken);
}

public interface IAddressGeocoder
{
    Task<(double Lat, double Lng, string? DisplayName)?> GeocodeAddressAsync(
        string street, string postcode, string city, CancellationToken cancellationToken);
}

internal sealed class DisabledGeocoder : IPostcodeGeocoder, IAddressGeocoder
{
    public Task<(double Lat, double Lng)?> GeocodeAsync(string postcode, CancellationToken cancellationToken) =>
        Task.FromResult<(double Lat, double Lng)?>(null);

    public Task<(double Lat, double Lng, string? DisplayName)?> GeocodeAddressAsync(
        string street, string postcode, string city, CancellationToken cancellationToken) =>
        Task.FromResult<(double Lat, double Lng, string? DisplayName)?>(null);
}

/// <summary>OpenStreetMap Nominatim client (structured search, Germany only, max. 1 request/s process-wide).</summary>
internal sealed class NominatimGeocoder(
    HttpClient http,
    IOptions<GeocodingOptions> options,
    TimeProvider time,
    ILogger<NominatimGeocoder> logger) : IPostcodeGeocoder, IAddressGeocoder
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTimeOffset _lastRequest = DateTimeOffset.MinValue;
    private static readonly TimeSpan MinInterval = TimeSpan.FromMilliseconds(1100);

    public async Task<(double Lat, double Lng)?> GeocodeAsync(string postcode, CancellationToken cancellationToken)
    {
        var hit = await SearchAsync($"postalcode={Uri.EscapeDataString(postcode)}", postcode, cancellationToken);
        return hit is { } h ? (h.Lat, h.Lng) : null;
    }

    public Task<(double Lat, double Lng, string? DisplayName)?> GeocodeAddressAsync(
        string street, string postcode, string city, CancellationToken cancellationToken) =>
        SearchAsync(
            $"street={Uri.EscapeDataString(street)}&postalcode={Uri.EscapeDataString(postcode)}&city={Uri.EscapeDataString(city)}",
            $"{street}, {postcode} {city}",
            cancellationToken);

    private async Task<(double Lat, double Lng, string? DisplayName)?> SearchAsync(string query, string label, CancellationToken ct)
    {
        var url = $"search?{query}&countrycodes=de&format=jsonv2&limit=1";
        if (!string.IsNullOrWhiteSpace(options.Value.ContactEmail))
        {
            url += $"&email={Uri.EscapeDataString(options.Value.ContactEmail)}";
        }

        await Gate.WaitAsync(ct);
        try
        {
            var wait = _lastRequest + MinInterval - time.GetUtcNow();
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, time, ct);
            }
            _lastRequest = time.GetUtcNow();

            using var response = await http.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Nominatim returned {Status} for {Query}", (int)response.StatusCode, label);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            if (json.RootElement.ValueKind != JsonValueKind.Array || json.RootElement.GetArrayLength() == 0)
            {
                return null;
            }

            var first = json.RootElement[0];
            var lat = double.Parse(first.GetProperty("lat").GetString()!, CultureInfo.InvariantCulture);
            var lng = double.Parse(first.GetProperty("lon").GetString()!, CultureInfo.InvariantCulture);
            var name = first.TryGetProperty("display_name", out var dn) ? dn.GetString() : null;
            return (lat, lng, name);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or FormatException or KeyNotFoundException)
        {
            logger.LogWarning(ex, "Geocoding {Query} failed", label);
            return null;
        }
        finally
        {
            Gate.Release();
        }
    }
}
