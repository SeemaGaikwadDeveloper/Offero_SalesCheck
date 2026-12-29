using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Offero.Application.Imports;
using Offero.Application.Notifications;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Jobs;

public static class JobsSetup
{
    /// <summary>
    /// Hangfire client + storage (API and worker). Storage is created lazily, so hosts with
    /// Jobs:Enabled=false never connect to it. With <paramref name="runServer"/> the host also
    /// processes jobs (worker only).
    /// </summary>
    public static IServiceCollection AddOfferoJobs(this IServiceCollection services, IConfiguration configuration, bool runServer)
    {
        services.Configure<JobsOptions>(configuration.GetSection(JobsOptions.SectionName));
        services.AddScoped<ImportJob>();
        services.AddScoped<SaleExpiryJob>();
        services.AddScoped<ImportScheduleSyncJob>();
        services.AddScoped<HangfireImportScheduler>();
        services.AddScoped<InlineImportScheduler>();
        services.AddScoped<IImportScheduler>(sp => sp.GetRequiredService<IOptions<JobsOptions>>().Value.Enabled
            ? sp.GetRequiredService<HangfireImportScheduler>()
            : sp.GetRequiredService<InlineImportScheduler>());
        services.AddScoped<AlertMatchingJob>();
        services.AddScoped<OutboxDispatchJob>();
        services.AddScoped<HangfireAlertTrigger>();
        services.AddScoped<IAlertTrigger>(sp => sp.GetRequiredService<IOptions<JobsOptions>>().Value.Enabled
            ? sp.GetRequiredService<HangfireAlertTrigger>()
            : new NoAlertTrigger());

        services.AddHangfire((sp, config) => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(
                bootstrap => bootstrap.UseNpgsqlConnection(
                    sp.GetRequiredService<IConfiguration>().GetConnectionString(DatabaseOptions.ConnectionStringName)),
                new PostgreSqlStorageOptions
                {
                    SchemaName = "hangfire",
                    PrepareSchemaIfNecessary = true,
                    QueuePollInterval = TimeSpan.FromSeconds(5),
                }));

        if (runServer)
        {
            services.AddHostedService<JobsStartup>(); // registered first: runs before the server starts
            services.AddHangfireServer((sp, server) =>
            {
                server.WorkerCount = Math.Max(1, sp.GetRequiredService<IOptions<JobsOptions>>().Value.WorkerCount);
                server.ServerName = $"offero-worker:{Environment.MachineName}";
            });
        }
        return services;
    }
}
