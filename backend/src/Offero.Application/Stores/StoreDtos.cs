using Offero.Application.Geo;
using Offero.Application.Sales;

namespace Offero.Application.Stores;

public sealed record StoreSummary(
    Guid Id,
    string Name,
    Guid RetailerId,
    string RetailerName,
    string RetailerSlug,
    string Street,
    string? HouseNumber,
    string Postcode,
    string City,
    double Lat,
    double Lng,
    double? DistanceMeters,
    bool IsSample);

public sealed record StoreSearchResult(IReadOnlyList<StoreSummary> Items, SearchCenter Center);

public sealed record StoreDetail(StoreSummary Store, string? Phone, IReadOnlyList<SaleListItem> Sales);

public interface IStoreQueries
{
    Task<StoreSearchResult> SearchAsync(StoreSearchQuery query, CancellationToken cancellationToken);

    Task<StoreDetail?> GetByIdAsync(Guid id, string locale, CancellationToken cancellationToken);
}
