using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Offero.Application;
using Offero.Application.Admin;
using Offero.Application.Common;
using Offero.Domain.Catalogue;
using Offero.Domain.Common;
using Offero.Infrastructure.Geo;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Admin;

internal sealed class AdminCatalogueService(
    OfferoDbContext db,
    IAddressGeocoder geocoder,
    IOptions<OfferoOptions> offero) : IAdminCatalogueService
{
    // ---------------------------------------------------------------- retailers

    public async Task<IReadOnlyList<AdminRetailer>> ListRetailersAsync(string? q, CancellationToken ct)
    {
        var query = db.Retailers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = $"%{q.Trim()}%";
            query = query.Where(r => EF.Functions.ILike(r.Name, pattern) || EF.Functions.ILike(r.Slug, pattern));
        }
        return await ProjectRetailers(query.OrderBy(r => r.Name)).ToListAsync(ct);
    }

    public async Task<AdminRetailer> GetRetailerAsync(Guid id, CancellationToken ct) =>
        await ProjectRetailers(db.Retailers.AsNoTracking().Where(r => r.Id == id)).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("Retailer", id);

    public async Task<AdminRetailer> CreateRetailerAsync(RetailerInput input, CancellationToken ct)
    {
        await EnsureUniqueRetailerSlugAsync(input.Slug, null, ct);
        var retailer = new Retailer();
        await ApplyAsync(retailer, input, ct);
        db.Retailers.Add(retailer);
        await db.SaveChangesAsync(ct);
        return await GetRetailerAsync(retailer.Id, ct);
    }

    public async Task<AdminRetailer> UpdateRetailerAsync(Guid id, RetailerInput input, CancellationToken ct)
    {
        var retailer = await db.Retailers.AsTracking().Include(r => r.Brands).FirstOrDefaultAsync(r => r.Id == id, ct)
                       ?? throw new NotFoundException("Retailer", id);
        await EnsureUniqueRetailerSlugAsync(input.Slug, id, ct);
        await ApplyAsync(retailer, input, ct);
        await db.SaveChangesAsync(ct);
        return await GetRetailerAsync(id, ct);
    }

    public async Task DeleteRetailerAsync(Guid id, CancellationToken ct)
    {
        var retailer = await db.Retailers.AsTracking().FirstOrDefaultAsync(r => r.Id == id, ct)
                       ?? throw new NotFoundException("Retailer", id);
        if (await db.Sales.AnyAsync(s => s.RetailerId == id, ct))
        {
            throw new ConflictException("This retailer has sales. Hide it instead of deleting it.");
        }
        db.Retailers.Remove(retailer); // stores cascade in the database
        await db.SaveChangesAsync(ct);
    }

    private async Task ApplyAsync(Retailer retailer, RetailerInput input, CancellationToken ct)
    {
        retailer.Name = input.Name.Trim();
        retailer.Slug = input.Slug;
        retailer.WebsiteUrl = Blank(input.WebsiteUrl);
        retailer.LogoUrl = Blank(input.LogoUrl);
        retailer.Description = Blank(input.Description);
        retailer.ShipsToDe = input.ShipsToDe;
        retailer.Status = input.Status;

        var brandIds = (input.BrandIds ?? []).Distinct().ToList();
        var brands = await db.Brands.AsTracking().Where(b => brandIds.Contains(b.Id)).ToListAsync(ct);
        if (brands.Count != brandIds.Count)
        {
            throw new RequestValidationException("brandIds", "One or more brands do not exist.");
        }
        SyncCollection(retailer.Brands, brands);
    }

    private async Task EnsureUniqueRetailerSlugAsync(string slug, Guid? exceptId, CancellationToken ct)
    {
        if (await db.Retailers.AnyAsync(r => r.Slug == slug && r.Id != exceptId, ct))
        {
            throw new RequestValidationException("slug", "This slug is already used by another retailer.");
        }
    }

    private IQueryable<AdminRetailer> ProjectRetailers(IQueryable<Retailer> query) =>
        query.Select(r => new AdminRetailer(
            r.Id, r.Name, r.Slug, r.WebsiteUrl, r.LogoUrl, r.Description, r.ShipsToDe, r.Status, r.IsSample,
            r.Stores.Count(), db.Sales.Count(s => s.RetailerId == r.Id),
            r.Brands.OrderBy(b => b.Name).Select(b => new NamedRef(b.Id, b.Name, b.Slug)).ToList(),
            r.UpdatedAt));

    // ---------------------------------------------------------------- brands

    public async Task<IReadOnlyList<AdminBrand>> ListBrandsAsync(string? q, CancellationToken ct)
    {
        var query = db.Brands.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = $"%{q.Trim()}%";
            query = query.Where(b => EF.Functions.ILike(b.Name, pattern));
        }
        return await query.OrderBy(b => b.Name)
            .Select(b => new AdminBrand(b.Id, b.Name, b.Slug, b.WebsiteUrl, b.IsSample, b.UpdatedAt))
            .ToListAsync(ct);
    }

    public async Task<AdminBrand> CreateBrandAsync(BrandInput input, CancellationToken ct)
    {
        await EnsureUniqueBrandSlugAsync(input.Slug, null, ct);
        var brand = new Brand { Name = input.Name.Trim(), Slug = input.Slug, WebsiteUrl = Blank(input.WebsiteUrl) };
        db.Brands.Add(brand);
        await db.SaveChangesAsync(ct);
        return ToDto(brand);
    }

    public async Task<AdminBrand> UpdateBrandAsync(Guid id, BrandInput input, CancellationToken ct)
    {
        var brand = await db.Brands.AsTracking().FirstOrDefaultAsync(b => b.Id == id, ct)
                    ?? throw new NotFoundException("Brand", id);
        await EnsureUniqueBrandSlugAsync(input.Slug, id, ct);
        brand.Name = input.Name.Trim();
        brand.Slug = input.Slug;
        brand.WebsiteUrl = Blank(input.WebsiteUrl);
        await db.SaveChangesAsync(ct);
        return ToDto(brand);
    }

    public async Task DeleteBrandAsync(Guid id, CancellationToken ct)
    {
        var brand = await db.Brands.AsTracking().FirstOrDefaultAsync(b => b.Id == id, ct)
                    ?? throw new NotFoundException("Brand", id);
        db.Brands.Remove(brand); // links to sales and retailers cascade
        await db.SaveChangesAsync(ct);
    }

    private async Task EnsureUniqueBrandSlugAsync(string slug, Guid? exceptId, CancellationToken ct)
    {
        if (await db.Brands.AnyAsync(b => b.Slug == slug && b.Id != exceptId, ct))
        {
            throw new RequestValidationException("slug", "This slug is already used by another brand.");
        }
    }

    private static AdminBrand ToDto(Brand b) => new(b.Id, b.Name, b.Slug, b.WebsiteUrl, b.IsSample, b.UpdatedAt);

    // ---------------------------------------------------------------- stores

    public async Task<IReadOnlyList<AdminStore>> ListStoresAsync(Guid? retailerId, string? q, CancellationToken ct)
    {
        var query = db.Stores.AsNoTracking();
        if (retailerId is { } rid)
        {
            query = query.Where(s => s.RetailerId == rid);
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = $"%{q.Trim()}%";
            query = query.Where(s => EF.Functions.ILike(s.Name, pattern) || EF.Functions.ILike(s.Street, pattern) || s.Postcode == q.Trim());
        }
        var rows = await ProjectStores(query.OrderBy(s => s.Retailer.Name).ThenBy(s => s.Name)).ToListAsync(ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<AdminStore> GetStoreAsync(Guid id, CancellationToken ct) =>
        ToDto(await ProjectStores(db.Stores.AsNoTracking().Where(s => s.Id == id)).FirstOrDefaultAsync(ct)
              ?? throw new NotFoundException("Store", id));

    public async Task<AdminStore> CreateStoreAsync(StoreInput input, CancellationToken ct)
    {
        var store = new Store();
        await ApplyAsync(store, input, ct);
        db.Stores.Add(store);
        await db.SaveChangesAsync(ct);
        return await GetStoreAsync(store.Id, ct);
    }

    public async Task<AdminStore> UpdateStoreAsync(Guid id, StoreInput input, CancellationToken ct)
    {
        var store = await db.Stores.AsTracking().FirstOrDefaultAsync(s => s.Id == id, ct)
                    ?? throw new NotFoundException("Store", id);
        if (store.RetailerId != input.RetailerId && await db.Sales.AnyAsync(s => s.Stores.Any(st => st.Id == id), ct))
        {
            throw new ConflictException("This store is linked to sales and cannot move to another retailer.");
        }
        await ApplyAsync(store, input, ct);
        await db.SaveChangesAsync(ct);
        return await GetStoreAsync(id, ct);
    }

    public async Task DeleteStoreAsync(Guid id, CancellationToken ct)
    {
        var store = await db.Stores.AsTracking().FirstOrDefaultAsync(s => s.Id == id, ct)
                    ?? throw new NotFoundException("Store", id);
        db.Stores.Remove(store); // sale_stores links cascade
        await db.SaveChangesAsync(ct);
    }

    public async Task<GeocodeResult?> GeocodeAsync(AddressInput input, CancellationToken ct)
    {
        var street = string.IsNullOrWhiteSpace(input.HouseNumber) ? input.Street : $"{input.HouseNumber} {input.Street}";
        var hit = await geocoder.GeocodeAddressAsync(street, input.Postcode, input.City ?? "Berlin", ct);
        return hit is { } h ? new GeocodeResult(h.Lat, h.Lng, h.DisplayName) : null;
    }

    private async Task ApplyAsync(Store store, StoreInput input, CancellationToken ct)
    {
        if (!await db.Retailers.AnyAsync(r => r.Id == input.RetailerId, ct))
        {
            throw new RequestValidationException("retailerId", "Retailer does not exist.");
        }

        var citySlug = input.CitySlug ?? offero.Value.DefaultCitySlug;
        var city = await db.Cities.AsNoTracking().Where(c => c.Slug == citySlug && c.IsActive)
                       .Select(c => new { c.Id, c.Name }).FirstOrDefaultAsync(ct)
                   ?? throw new RequestValidationException("citySlug", $"City '{citySlug}' is not available.");

        double lat, lng;
        if (input.Lat is { } la && input.Lng is { } ln)
        {
            (lat, lng) = (la, ln);
        }
        else
        {
            var geo = await GeocodeAsync(new AddressInput(input.Street, input.HouseNumber, input.Postcode, city.Name), ct)
                      ?? throw new RequestValidationException("lat", "The address could not be located. Enter the coordinates manually.");
            (lat, lng) = (geo.Lat, geo.Lng);
        }

        store.RetailerId = input.RetailerId;
        store.Name = input.Name.Trim();
        store.Street = input.Street.Trim();
        store.HouseNumber = Blank(input.HouseNumber);
        store.Postcode = input.Postcode;
        store.CityId = city.Id;
        store.Location = GeoPoints.Create(lat, lng);
        store.Phone = Blank(input.Phone);
        store.Status = input.Status;
    }

    // The geography point is loaded as a whole; lat/lng are read in memory.
    private static IQueryable<StoreRow> ProjectStores(IQueryable<Store> query) =>
        query.Select(s => new StoreRow(
            s.Id, s.RetailerId, s.Retailer.Name, s.Name, s.Street, s.HouseNumber, s.Postcode, s.City.Slug, s.City.Name,
            s.Location, s.Phone, s.Status, s.IsSample, s.UpdatedAt));

    private static AdminStore ToDto(StoreRow r) => new(
        r.Id, r.RetailerId, r.RetailerName, r.Name, r.Street, r.HouseNumber, r.Postcode, r.CitySlug, r.City,
        r.Location.Y, r.Location.X, r.Phone, r.Status, r.IsSample, r.UpdatedAt);

    private sealed record StoreRow(
        Guid Id, Guid RetailerId, string RetailerName, string Name, string Street, string? HouseNumber, string Postcode,
        string CitySlug, string City, NetTopologySuite.Geometries.Point Location, string? Phone, StoreStatus Status,
        bool IsSample, DateTimeOffset UpdatedAt);

    // ---------------------------------------------------------------- helpers

    internal static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    internal static void SyncCollection<T>(ICollection<T> current, IReadOnlyCollection<T> desired) where T : Entity
    {
        foreach (var item in current.Where(c => desired.All(d => d.Id != c.Id)).ToList())
        {
            current.Remove(item);
        }
        foreach (var item in desired.Where(d => current.All(c => c.Id != d.Id)))
        {
            current.Add(item);
        }
    }
}
