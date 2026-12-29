using Microsoft.EntityFrameworkCore;
using Offero.Application.Sales;
using Offero.Application.Stores;
using Offero.Domain.Catalogue;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Queries;

internal sealed class StoreQueries(OfferoDbContext db, SearchCenterResolver centers, ISaleQueries sales) : IStoreQueries
{
    public async Task<StoreSearchResult> SearchAsync(StoreSearchQuery query, CancellationToken cancellationToken)
    {
        var center = await centers.ResolveAsync(query, cancellationToken);
        var point = center.Point;

        var stores = db.Stores.AsNoTracking()
            .Where(st => st.Status == StoreStatus.Active && st.Retailer.Status == RetailerStatus.Active);
        stores = center.RadiusMeters is { } radius
            ? stores.Where(st => st.Location.IsWithinDistance(point, radius))
            : stores.Where(st => st.CityId == center.CityId);
        if (query.RetailerId is { } retailerId)
        {
            stores = stores.Where(st => st.RetailerId == retailerId);
        }

        var items = await StoreProjection.ToSummariesAsync(
            stores, point, query.Limit ?? StoreSearchQuery.DefaultLimit, cancellationToken);
        return new StoreSearchResult(items, center.Dto);
    }

    public async Task<StoreDetail?> GetByIdAsync(Guid id, string locale, CancellationToken cancellationToken)
    {
        var visible = db.Stores.AsNoTracking()
            .Where(st => st.Id == id && st.Status == StoreStatus.Active && st.Retailer.Status == RetailerStatus.Active);

        var summary = (await StoreProjection.ToSummariesAsync(visible, null, 1, cancellationToken)).FirstOrDefault();
        if (summary is null)
        {
            return null;
        }

        var phone = await visible.Select(st => st.Phone).FirstOrDefaultAsync(cancellationToken);
        var storeSales = await sales.ListForStoreAsync(id, locale, cancellationToken);
        return new StoreDetail(summary, phone, storeSales);
    }
}
