using Microsoft.EntityFrameworkCore;
using Offero.Application.Geo;
using Offero.Domain.Common;
using Offero.Domain.Geography;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Geo;

/// <summary>Postcode centroid from the postcodes table; falls back to the geocoder and caches the result.</summary>
internal sealed class PostcodeLookup(OfferoDbContext db, IPostcodeGeocoder geocoder) : IPostcodeLookup
{
    public async Task<PostcodeLocation?> FindAsync(string code, CancellationToken cancellationToken)
    {
        var cached = await db.Postcodes.AsNoTracking()
            .Where(p => p.Code == code)
            .Select(p => p.Centroid)
            .FirstOrDefaultAsync(cancellationToken);
        if (cached is not null)
        {
            return new PostcodeLocation(code, cached.Y, cached.X);
        }

        var result = await geocoder.GeocodeAsync(code, cancellationToken);
        if (result is not { } point)
        {
            return null;
        }

        db.Postcodes.Add(new Postcode
        {
            Code = code,
            Centroid = GeoPoints.Create(point.Lat, point.Lng),
            Source = Postcode.SourceGeocoder,
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Another request cached the same postcode concurrently – fine.
        }
        finally
        {
            db.ChangeTracker.Clear();
        }

        return new PostcodeLocation(code, point.Lat, point.Lng);
    }
}
