using Microsoft.EntityFrameworkCore;
using Offero.Application.Common;
using Offero.Application.Reference;
using Offero.Domain.Common;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Queries;

internal sealed class ReferenceQueries(OfferoDbContext db) : IReferenceQueries
{
    public async Task<IReadOnlyList<CityDto>> CitiesAsync(CancellationToken cancellationToken)
    {
        var cities = await db.Cities.AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new { c.Slug, c.Name, c.Centroid })
            .ToListAsync(cancellationToken);
        return cities.Select(c => new CityDto(c.Slug, c.Name, c.Centroid.Y, c.Centroid.X)).ToList();
    }

    public async Task<IReadOnlyList<CategoryRef>> CategoriesAsync(string locale, CancellationToken cancellationToken)
    {
        var english = locale == Locales.English;
        return await db.Categories.AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .Select(c => new CategoryRef(c.Id, c.Slug, english ? c.NameEn : c.NameDe))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<NamedRef>> BrandsAsync(CancellationToken cancellationToken) =>
        await db.Brands.AsNoTracking()
            .OrderBy(b => b.Name)
            .Select(b => new NamedRef(b.Id, b.Name, b.Slug))
            .ToListAsync(cancellationToken);
}
