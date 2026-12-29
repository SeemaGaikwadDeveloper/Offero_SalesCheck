using Offero.Application.Common;
using Offero.Application.Stores;

namespace Offero.Application.Retailers;

public sealed record RetailerListItem(
    Guid Id,
    string Name,
    string Slug,
    string? LogoUrl,
    int StoreCount,
    int ActiveSaleCount,
    bool IsSample);

public sealed record RetailerDetail(
    Guid Id,
    string Name,
    string Slug,
    string? WebsiteUrl,
    string? LogoUrl,
    string? Description,
    bool ShipsToDe,
    bool IsSample,
    int ActiveSaleCount,
    IReadOnlyList<NamedRef> Brands,
    IReadOnlyList<StoreSummary> Stores);

public interface IRetailerQueries
{
    Task<IReadOnlyList<RetailerListItem>> ListAsync(CancellationToken cancellationToken);

    Task<RetailerDetail?> GetBySlugAsync(string slug, CancellationToken cancellationToken);
}
