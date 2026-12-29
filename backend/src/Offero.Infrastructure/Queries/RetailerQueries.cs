using Microsoft.EntityFrameworkCore;
using Offero.Application.Common;
using Offero.Application.Retailers;
using Offero.Domain.Catalogue;
using Offero.Domain.Sales;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Queries;

internal sealed class RetailerQueries(OfferoDbContext db, TimeProvider time) : IRetailerQueries
{
    private const int MaxStores = 200;

    public async Task<IReadOnlyList<RetailerListItem>> ListAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        return await db.Retailers.AsNoTracking()
            .Where(r => r.Status == RetailerStatus.Active)
            .OrderBy(r => r.Name)
            .Select(r => new RetailerListItem(
                r.Id, r.Name, r.Slug, r.LogoUrl,
                r.Stores.Count(st => st.Status == StoreStatus.Active),
                db.Sales.Count(s => s.RetailerId == r.Id && s.Status == SaleStatus.Published
                                    && s.StartsAt <= now && (s.EndsAt == null || s.EndsAt > now)),
                r.IsSample))
            .ToListAsync(cancellationToken);
    }

    public async Task<RetailerDetail?> GetBySlugAsync(string slug, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var retailer = await db.Retailers.AsNoTracking()
            .Where(r => r.Slug == slug && r.Status == RetailerStatus.Active)
            .Select(r => new
            {
                r.Id, r.Name, r.Slug, r.WebsiteUrl, r.LogoUrl, r.Description, r.ShipsToDe, r.IsSample,
                ActiveSaleCount = db.Sales.Count(s => s.RetailerId == r.Id && s.Status == SaleStatus.Published
                                                      && s.StartsAt <= now && (s.EndsAt == null || s.EndsAt > now)),
                Brands = r.Brands.OrderBy(b => b.Name).Select(b => new NamedRef(b.Id, b.Name, b.Slug)).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (retailer is null)
        {
            return null;
        }

        var stores = await StoreProjection.ToSummariesAsync(
            db.Stores.AsNoTracking().Where(st => st.RetailerId == retailer.Id && st.Status == StoreStatus.Active),
            null, MaxStores, cancellationToken);

        return new RetailerDetail(
            retailer.Id, retailer.Name, retailer.Slug, retailer.WebsiteUrl, retailer.LogoUrl, retailer.Description,
            retailer.ShipsToDe, retailer.IsSample, retailer.ActiveSaleCount, retailer.Brands, stores);
    }
}
