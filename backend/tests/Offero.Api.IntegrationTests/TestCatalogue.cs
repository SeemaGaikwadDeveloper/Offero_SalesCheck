using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Offero.Domain.Catalogue;
using Offero.Domain.Common;
using Offero.Domain.Geography;
using Offero.Domain.Sales;
using Offero.Infrastructure.Persistence;

namespace Offero.Api.IntegrationTests;

/// <summary>
/// Deterministic test data around Alexanderplatz.
///   A1 Alexanderplatz (0 km) · B1 Tauentzienstraße (~5.3 km) · A2 Steglitz (~9.5 km)
///   S1 A seasonal in-store 20–50 %, ends +10 d       S2 B flash both ≤30 %, ends +1 d
///   S3 C clearance online ≤70 %, no end              S4 A mid-season in-store only at A2 ≤40 %, ends +5 d
///   S5 future · S6 ended · S7 draft  → never visible
/// </summary>
public static class TestCatalogue
{
    public static readonly (double Lat, double Lng) Alexanderplatz = (52.5219, 13.4132);

    public static readonly Guid BerlinId = Guid.Parse("0193f6a0-0000-7000-8000-000000000001");

    public static readonly Guid RetailerA = Guid.Parse("00000000-0000-7000-8000-00000000a000");
    public static readonly Guid RetailerB = Guid.Parse("00000000-0000-7000-8000-00000000b000");
    public static readonly Guid RetailerC = Guid.Parse("00000000-0000-7000-8000-00000000c000");
    public static readonly Guid StoreA1 = Guid.Parse("00000000-0000-7000-8000-00000000a001");
    public static readonly Guid StoreA2 = Guid.Parse("00000000-0000-7000-8000-00000000a002");
    public static readonly Guid StoreB1 = Guid.Parse("00000000-0000-7000-8000-00000000b001");
    public static readonly Guid BrandX = Guid.Parse("00000000-0000-7000-8000-0000000000b1");
    public static readonly Guid BrandY = Guid.Parse("00000000-0000-7000-8000-0000000000b2");
    public static readonly Guid S1 = Guid.Parse("00000000-0000-7000-8000-000000000051");
    public static readonly Guid S2 = Guid.Parse("00000000-0000-7000-8000-000000000052");
    public static readonly Guid S3 = Guid.Parse("00000000-0000-7000-8000-000000000053");
    public static readonly Guid S4 = Guid.Parse("00000000-0000-7000-8000-000000000054");
    public static readonly Guid S5 = Guid.Parse("00000000-0000-7000-8000-000000000055");
    public static readonly Guid S6 = Guid.Parse("00000000-0000-7000-8000-000000000056");
    public static readonly Guid S7 = Guid.Parse("00000000-0000-7000-8000-000000000057");

    public static async Task SeedAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OfferoDbContext>();
        var now = DateTimeOffset.UtcNow;
        var categories = await db.Categories.AsTracking().ToDictionaryAsync(c => c.Slug);

        var brandX = new Brand { Id = BrandX, Name = "Brand X", Slug = "brand-x" };
        var brandY = new Brand { Id = BrandY, Name = "Brand Y", Slug = "brand-y" };

        Store NewStore(Guid id, string name, string street, string postcode, double lat, double lng) => new()
        {
            Id = id, Name = name, Street = street, Postcode = postcode, CityId = BerlinId, Location = GeoPoints.Create(lat, lng),
        };

        var a1 = NewStore(StoreA1, "Test Mode Alexanderplatz", "Alexanderplatz", "10178", 52.5219, 13.4132);
        var a2 = NewStore(StoreA2, "Test Mode Steglitz", "Schloßstraße", "12163", 52.4573, 13.3210);
        var b1 = NewStore(StoreB1, "Test Sport Tauentzien", "Tauentzienstraße", "10789", 52.5017, 13.3420);

        var retailerA = new Retailer { Id = RetailerA, Name = "Test Mode", Slug = "test-mode", Stores = [a1, a2], Brands = [brandX] };
        var retailerB = new Retailer { Id = RetailerB, Name = "Test Sport", Slug = "test-sport", Stores = [b1], Brands = [brandY] };
        var retailerC = new Retailer { Id = RetailerC, Name = "Test Online", Slug = "test-online" };

        db.Retailers.AddRange(retailerA, retailerB, retailerC);
        db.Postcodes.Add(new Postcode { Code = "10178", CityId = BerlinId, Centroid = GeoPoints.Create(52.5219, 13.4132), Source = Postcode.SourceImport });

        Sale NewSale(Guid id, Retailer retailer, string title, SaleType type, SaleChannel channel, int? min, int? max,
            DateTimeOffset starts, DateTimeOffset? ends, bool publish = true)
        {
            var sale = new Sale
            {
                Id = id, Retailer = retailer, Title = title, SaleType = type, Channel = channel,
                StartsAt = starts, EndsAt = ends, SourceUrl = $"https://example.com/test/{id}",
                Fingerprint = SaleFingerprint.Compute(retailer.Slug, title, type, starts), LastCheckedAt = now,
            };
            sale.SetDiscount(min, max, null);
            if (publish)
            {
                sale.ChangeStatus(SaleStatus.PendingReview, now);
                sale.ChangeStatus(SaleStatus.Published, now);
            }
            return sale;
        }

        var s1 = NewSale(S1, retailerA, "Winterschlussverkauf Test", SaleType.Seasonal, SaleChannel.InStore, 20, 50, now.AddDays(-2), now.AddDays(10));
        s1.Brands.Add(brandX);
        s1.Categories.Add(categories["women"]);
        s1.Translations.Add(new SaleTranslation { Locale = "en", Title = "Winter sale test" });

        var s2 = NewSale(S2, retailerB, "Flash-Sale Test", SaleType.Flash, SaleChannel.Both, null, 30, now.AddHours(-3), now.AddDays(1));
        s2.Brands.Add(brandY);
        s2.Categories.Add(categories["shoes"]);

        var s3 = NewSale(S3, retailerC, "Online-Räumung Test", SaleType.Clearance, SaleChannel.Online, null, 70, now.AddDays(-1), null);

        var s4 = NewSale(S4, retailerA, "Mid-Season nur Steglitz", SaleType.MidSeason, SaleChannel.InStore, null, 40, now.AddDays(-1), now.AddDays(5));
        s4.AppliesToAllStores = false;
        s4.Stores.Add(a2);

        var s5 = NewSale(S5, retailerA, "Zukunft", SaleType.Seasonal, SaleChannel.InStore, null, 10, now.AddDays(3), now.AddDays(6));
        var s6 = NewSale(S6, retailerB, "Beendet", SaleType.Seasonal, SaleChannel.InStore, null, 10, now.AddDays(-10), now.AddDays(-1));
        var s7 = NewSale(S7, retailerA, "Entwurf", SaleType.Seasonal, SaleChannel.InStore, null, 10, now.AddDays(-1), now.AddDays(6), publish: false);

        db.Sales.AddRange(s1, s2, s3, s4, s5, s6, s7);
        await db.SaveChangesAsync();
    }
}
