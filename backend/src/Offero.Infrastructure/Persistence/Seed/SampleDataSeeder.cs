using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Offero.Application.Common;
using Offero.Domain.Catalogue;
using Offero.Connectors.AffiliateFeed;
using Offero.Domain.Common;
using Offero.Domain.Imports;
using Offero.Domain.Sales;

namespace Offero.Infrastructure.Persistence.Seed;

/// <summary>
/// Development only. Deletes every row flagged is_sample and re-inserts the fictional Berlin
/// sample set with dates relative to "now", so the sample sales are always current.
/// </summary>
internal sealed class SampleDataSeeder(OfferoDbContext db, TimeProvider time, ILogger<SampleDataSeeder> logger)
{
    private const string ResourceName = "seed/berlin-sample.json";
    private const string CitySlug = "berlin";

    /// <summary>Fixed id, so the recurring Hangfire job of the sample source survives a reseed.</summary>
    public static readonly Guid SampleDataSourceId = Guid.Parse("0193f6a0-0000-7000-8000-000000000301");

    public async Task ReseedAsync(CancellationToken cancellationToken)
    {
        var data = Load();
        var now = time.GetUtcNow();
        db.SuppressAudit = true; // bulk fictional data, not editorial changes

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Sales, stores and join rows cascade from retailers/brands in the database.
        await db.Sales.Where(s => s.IsSample).ExecuteDeleteAsync(cancellationToken);
        await db.DataSources.Where(d => d.IsSample).ExecuteDeleteAsync(cancellationToken); // runs, items, errors cascade
        await db.Retailers.Where(r => r.IsSample).ExecuteDeleteAsync(cancellationToken);
        await db.Brands.Where(b => b.IsSample).ExecuteDeleteAsync(cancellationToken);

        var city = await db.Cities.SingleAsync(c => c.Slug == CitySlug, cancellationToken);
        var categories = await db.Categories.AsTracking().ToDictionaryAsync(c => c.Slug, cancellationToken);

        var brands = data.Brands.ToDictionary(
            b => b.Key,
            b => new Brand { Name = b.Name, Slug = Slug(b.Name), WebsiteUrl = $"https://example.com/sample/brands/{b.Key}", IsSample = true });
        db.Brands.AddRange(brands.Values);

        var retailers = new Dictionary<string, Retailer>();
        var stores = new Dictionary<string, Store>();
        foreach (var r in data.Retailers)
        {
            var retailer = new Retailer
            {
                Name = r.Name,
                Slug = r.Slug,
                Description = r.Description,
                WebsiteUrl = $"https://example.com/sample/{r.Slug}",
                ShipsToDe = true,
                IsSample = true,
                Brands = r.Brands.Select(k => brands[k]).ToList(),
            };
            foreach (var s in r.Stores)
            {
                var store = new Store
                {
                    Retailer = retailer,
                    Name = s.Name,
                    Street = s.Street,
                    HouseNumber = s.HouseNumber,
                    Postcode = s.Postcode,
                    CityId = city.Id,
                    Location = GeoPoints.Create(s.Lat, s.Lng),
                    IsSample = true,
                };
                retailer.Stores.Add(store);
                stores.Add(s.Key, store);
            }
            retailers.Add(r.Key, retailer);
        }
        db.Retailers.AddRange(retailers.Values);

        var index = 0;
        foreach (var s in data.Sales)
        {
            index++;
            var retailer = retailers[s.Retailer];
            var startsAt = now.AddHours(s.StartsInHours);
            var saleType = Parse<SaleType>(s.SaleType);
            var sale = new Sale
            {
                Retailer = retailer,
                Title = s.Title,
                Description = s.Description,
                Language = Locales.German,
                SaleType = saleType,
                Channel = Parse<SaleChannel>(s.Channel),
                StartsAt = startsAt,
                EndsAt = s.EndsInHours is { } end ? now.AddHours(end) : null,
                AppliesToAllStores = s.Stores is null || s.Stores.Count == 0,
                SourceUrl = $"https://example.com/sample/{retailer.Slug}/sale-{index}",
                Fingerprint = SaleFingerprint.Compute(retailer.Slug, s.Title, saleType, startsAt),
                LastCheckedAt = now,
                IsSample = true,
                AlertsProcessedAt = now, // seeded on every start: never announce these as "new"
                Stores = (s.Stores ?? []).Select(k => stores[k]).ToList(),
                Brands = (s.Brands ?? []).Select(k => brands[k]).ToList(),
                Categories = (s.Categories ?? []).Select(k => categories[k]).ToList(),
            };
            sale.SetDiscount(s.DiscountMin, s.DiscountMax, s.DiscountText);
            if (s.TitleEn is not null)
            {
                sale.Translations.Add(new SaleTranslation { Locale = Locales.English, Title = s.TitleEn, Description = s.DescriptionEn });
            }
            sale.ChangeStatus(SaleStatus.PendingReview, now);
            sale.ChangeStatus(SaleStatus.Published, now);
            db.Sales.Add(sale);
        }

        // A SAMPLE affiliate feed (bundled CSV) so the import pipeline can be tried locally.
        db.DataSources.Add(new DataSource
        {
            Id = SampleDataSourceId,
            Name = "Nordlicht Mode – Beispiel-Feed (SAMPLE)",
            ConnectorType = AffiliateFeedConnector.TypeName,
            Retailer = retailers["nordlicht"],
            Configuration = """
                {"filePath":"nordlicht-sample.csv","landingUrl":"https://example.com/sample/nordlicht-mode/sale","minDiscountPct":10,"minDiscountedProducts":3,"channel":"online","language":"de"}
                """,
            ScheduleCron = "0 */6 * * *",
            IsEnabled = true,
            AutoPublish = false,
            ExpireWhenMissing = true,
            TermsReviewedAt = now,
            TermsNotes = "Fictional sample feed for development – no third-party terms apply.",
            IsSample = true,
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();

        logger.LogInformation(
            "Seeded SAMPLE data: {Retailers} retailers, {Stores} stores, {Brands} brands, {Sales} sales",
            retailers.Count, stores.Count, brands.Count, data.Sales.Count);
    }

    private static TEnum Parse<TEnum>(string value) where TEnum : struct, Enum =>
        EnumParsing.TryParse<TEnum>(value, out var result)
            ? result
            : throw new InvalidOperationException($"Invalid {typeof(TEnum).Name} '{value}' in sample data.");

    private static string Slug(string name) => SaleFingerprint.Normalise(name).Replace(' ', '-');

    private static SampleData Load()
    {
        using var stream = typeof(SampleDataSeeder).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' not found.");
        return JsonSerializer.Deserialize<SampleData>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("Sample data is empty.");
    }

    private sealed record SampleData(List<SampleBrand> Brands, List<SampleRetailer> Retailers, List<SampleSale> Sales);

    private sealed record SampleBrand(string Key, string Name);

    private sealed record SampleRetailer(string Key, string Name, string Slug, string? Description, List<string> Brands, List<SampleStore> Stores);

    private sealed record SampleStore(string Key, string Name, string Street, string? HouseNumber, string Postcode, double Lat, double Lng);

    private sealed record SampleSale(
        string Retailer, string SaleType, string Channel, string Title, string? TitleEn,
        string? Description, string? DescriptionEn, int? DiscountMin, int? DiscountMax, string? DiscountText,
        double StartsInHours, double? EndsInHours, List<string>? Stores, List<string>? Brands, List<string>? Categories);
}
