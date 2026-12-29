using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using Offero.Application.Stores;
using Offero.Domain.Catalogue;

namespace Offero.Infrastructure.Queries;

internal static class StoreProjection
{
    /// <summary>Loads store summaries, nearest first when <paramref name="from"/> is given, otherwise by name.</summary>
    public static async Task<IReadOnlyList<StoreSummary>> ToSummariesAsync(
        IQueryable<Store> stores, Point? from, int limit, CancellationToken cancellationToken)
    {
        if (from is null)
        {
            var rows = await stores.OrderBy(s => s.Name).Take(limit)
                .Select(s => new Row(s.Id, s.Name, s.RetailerId, s.Retailer.Name, s.Retailer.Slug, s.Street,
                    s.HouseNumber, s.Postcode, s.City.Name, s.Location, null, s.IsSample))
                .ToListAsync(cancellationToken);
            return rows.Select(Map).ToList();
        }

        var nearest = await stores.OrderBy(s => s.Location.Distance(from)).Take(limit)
            .Select(s => new Row(s.Id, s.Name, s.RetailerId, s.Retailer.Name, s.Retailer.Slug, s.Street,
                s.HouseNumber, s.Postcode, s.City.Name, s.Location, s.Location.Distance(from), s.IsSample))
            .ToListAsync(cancellationToken);
        return nearest.Select(Map).ToList();
    }

    private static StoreSummary Map(Row r) => new(
        r.Id, r.Name, r.RetailerId, r.RetailerName, r.RetailerSlug, r.Street, r.HouseNumber, r.Postcode, r.City,
        r.Location.Y, r.Location.X, r.DistanceMeters is { } d ? Math.Round(d) : null, r.IsSample);

    private sealed record Row(
        Guid Id, string Name, Guid RetailerId, string RetailerName, string RetailerSlug, string Street,
        string? HouseNumber, string Postcode, string City, Point Location, double? DistanceMeters, bool IsSample);
}
