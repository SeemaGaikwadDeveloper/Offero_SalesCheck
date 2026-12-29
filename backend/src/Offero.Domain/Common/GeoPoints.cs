using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace Offero.Domain.Common;

/// <summary>WGS 84 points (SRID 4326). NetTopologySuite uses X = longitude, Y = latitude.</summary>
public static class GeoPoints
{
    public const int Srid = 4326;

    private static readonly GeometryFactory Factory = NtsGeometryServices.Instance.CreateGeometryFactory(Srid);

    public static Point Create(double latitude, double longitude)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(latitude, -90);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(latitude, 90);
        ArgumentOutOfRangeException.ThrowIfLessThan(longitude, -180);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(longitude, 180);
        return Factory.CreatePoint(new Coordinate(longitude, latitude));
    }
}
