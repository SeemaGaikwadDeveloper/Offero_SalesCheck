using Offero.Application.Common;

namespace Offero.Application.Reference;

public sealed record CityDto(string Slug, string Name, double Lat, double Lng);

public interface IReferenceQueries
{
    Task<IReadOnlyList<CityDto>> CitiesAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<CategoryRef>> CategoriesAsync(string locale, CancellationToken cancellationToken);

    Task<IReadOnlyList<NamedRef>> BrandsAsync(CancellationToken cancellationToken);
}
