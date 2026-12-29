using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Offero.Application.Accounts;
using Offero.Application.Admin;
using Offero.Application.Geo;
using Offero.Application.Imports;
using Offero.Application.Notifications;
using Offero.Application.Reference;
using Offero.Application.Retailers;
using Offero.Application.Security;
using Offero.Infrastructure.Accounts;
using Offero.Infrastructure.Admin;
using Offero.Application.Sales;
using Offero.Application.Stores;
using Offero.Infrastructure.Geo;
using Offero.Infrastructure.Health;
using Offero.Infrastructure.Identity;
using Offero.Infrastructure.Imports;
using Offero.Infrastructure.Notifications;
using Offero.Infrastructure.Persistence;
using Offero.Infrastructure.Persistence.Migrations;
using Offero.Infrastructure.Persistence.Seed;
using Offero.Infrastructure.Queries;

namespace Offero.Infrastructure;

public static class DependencyInjection
{
    public const string ReadyTag = "ready";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        services.Configure<GeocodingOptions>(configuration.GetSection(GeocodingOptions.SectionName));

        // One pooled data source for EF Core, the migrator and health checks.
        // Resolved lazily so test hosts can override the connection string.
        services.AddSingleton(sp =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>()
                .GetConnectionString(DatabaseOptions.ConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"Connection string '{DatabaseOptions.ConnectionStringName}' is not configured. " +
                    "In Docker it comes from .env (run scripts/setup-dev.sh); for 'dotnet run' the same script sets it as a user secret.");
            var builder = new NpgsqlDataSourceBuilder(connectionString);
            builder.UseNetTopologySuite();
            return builder.Build();
        });

        services.AddDbContext<OfferoDbContext>((sp, options) => options
            .UseNpgsql(sp.GetRequiredService<NpgsqlDataSource>(), npgsql => npgsql
                .UseNetTopologySuite()
                .UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));

        services.AddSingleton<SqlMigrator>();
        services.AddScoped<SampleDataSeeder>();

        // Geocoding (postcode → centroid), cached in the postcodes table.
        services.AddHttpClient<NominatimGeocoder>((sp, http) =>
        {
            var geo = sp.GetRequiredService<IOptions<GeocodingOptions>>().Value;
            http.BaseAddress = new Uri(geo.NominatimBaseUrl);
            http.Timeout = TimeSpan.FromSeconds(5);
            http.DefaultRequestHeaders.UserAgent.ParseAdd(geo.UserAgent);
        });
        services.AddScoped<IPostcodeGeocoder>(Geocoder<IPostcodeGeocoder>);
        services.AddScoped<IAddressGeocoder>(Geocoder<IAddressGeocoder>);
        services.AddScoped<IPostcodeLookup, PostcodeLookup>();

        // Read side.
        services.AddScoped<SearchCenterResolver>();
        services.AddScoped<ISaleQueries, SaleQueries>();
        services.AddScoped<IStoreQueries, StoreQueries>();
        services.AddScoped<IRetailerQueries, RetailerQueries>();
        services.AddScoped<IReferenceQueries, ReferenceQueries>();

        // Admin.
        services.AddScoped<IAdminCatalogueService, AdminCatalogueService>();
        services.AddScoped<IAdminSaleService, AdminSaleService>();
        services.AddScoped<IAuditLogQueries, AuditLogQueries>();

        // Imports (connectors are registered by AddConnectors; scheduling by AddOfferoJobs).
        services.AddScoped<IImportPipeline, ImportPipeline>();
        services.AddScoped<IDataSourceService, DataSourceService>();
        services.AddScoped<IImportRunQueries, ImportRunQueries>();
        services.AddScoped<IDuplicateService, DuplicateService>();

        // Accounts and e-mail alerts.
        services.AddOptions<NotificationOptions>()
            .Bind(configuration.GetSection(NotificationOptions.SectionName))
            .Validate(o => o.TokenSigningKey.Length >= 32,
                "Notifications:TokenSigningKey must be set (at least 32 random characters). Run scripts/setup-dev.sh for development.")
            .Validate(o => Uri.TryCreate(o.PublicWebUrl, UriKind.Absolute, out _), "Notifications:PublicWebUrl must be an absolute URL.")
            .ValidateOnStart();
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.AddSingleton<NotificationSecrets>();
        services.AddSingleton<IEmailSender, MailKitEmailSender>();
        services.AddScoped<AccountService>();
        services.AddScoped<IAccountService>(sp => sp.GetRequiredService<AccountService>());
        services.AddScoped<IAccountMailer, AccountMailer>();
        services.AddScoped<IUnsubscribeService, UnsubscribeService>();

        services.AddHealthChecks()
            .AddCheck<PostgresHealthCheck>("postgres", tags: [ReadyTag]);

        return services;
    }

    private static readonly DisabledGeocoder Disabled = new();

    private static T Geocoder<T>(IServiceProvider sp) where T : class =>
        (T)(object)(sp.GetRequiredService<IOptions<GeocodingOptions>>().Value.NominatimEnabled
            ? (object)sp.GetRequiredService<NominatimGeocoder>()
            : Disabled);

    /// <summary>API host only: migrations, production sample-data guard and dev sample seeding at start-up.</summary>
    public static IServiceCollection AddDatabaseInitialization(this IServiceCollection services)
    {
        services.AddHostedService<DatabaseInitializer>();
        return services;
    }
}
