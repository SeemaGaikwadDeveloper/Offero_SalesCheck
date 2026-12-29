using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;
using Offero.Application;
using Offero.Application.Common;
using Offero.Application.Geo;
using Offero.Domain.Common;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Queries;

/// <param name="Point">Search centre.</param>
/// <param name="RadiusMeters">Null ⇒ city-wide search (stores in <paramref name="CityId"/>).</param>
/// <param name="CityId">City for city-wide searches; null for radius searches.</param>
/// <param name="Dto">The centre as returned to API clients.</param>
internal sealed record ResolvedCenter(Point Point, double? RadiusMeters, Guid? CityId, SearchCenter Dto);

/// <summary>Turns lat/lng, postcode or city into a search centre. Precedence: coordinates → postcode → city.</summary>
internal sealed class SearchCenterResolver(OfferoDbContext db, IPostcodeLookup postcodes, IOptions<OfferoOptions> options)
{
    public async Task<ResolvedCenter> ResolveAsync(ILocationQuery query, CancellationToken cancellationToken)
    {
        if (query.Lat is { } lat && query.Lng is { } lng)
        {
            var radius = query.RadiusKm ?? LocationRules.DefaultRadiusKm;
            return new ResolvedCenter(GeoPoints.Create(lat, lng), radius * 1000, null,
                new SearchCenter(lat, lng, radius, "coordinates", null));
        }

        if (query.Postcode is { } code)
        {
            var found = await postcodes.FindAsync(code, cancellationToken)
                        ?? throw new RequestValidationException("postcode", $"Postcode {code} could not be found.");
            var radius = query.RadiusKm ?? LocationRules.DefaultRadiusKm;
            return new ResolvedCenter(GeoPoints.Create(found.Lat, found.Lng), radius * 1000, null,
                new SearchCenter(found.Lat, found.Lng, radius, "postcode", code));
        }

        var slug = query.City ?? options.Value.DefaultCitySlug;
        var city = await db.Cities.AsNoTracking()
                       .Where(c => c.Slug == slug && c.IsActive)
                       .Select(c => new { c.Id, c.Name, c.Centroid })
                       .FirstOrDefaultAsync(cancellationToken)
                   ?? throw new RequestValidationException("city", $"City '{slug}' is not available.");

        var cityRadius = query.RadiusKm;
        return new ResolvedCenter(city.Centroid, cityRadius * 1000, cityRadius is null ? city.Id : null,
            new SearchCenter(city.Centroid.Y, city.Centroid.X, cityRadius, "city", city.Name));
    }
}
