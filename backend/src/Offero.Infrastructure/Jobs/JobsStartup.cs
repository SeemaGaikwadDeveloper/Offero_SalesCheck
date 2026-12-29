using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Offero.Application.Imports;

namespace Offero.Infrastructure.Jobs;

/// <summary>
/// Worker only, before the Hangfire server starts: registers the fixed recurring jobs and the
/// per-source import jobs. The API owns the schema, so this waits until its migrations have run.
/// </summary>
internal sealed class JobsStartup(
    IServiceProvider services,
    IRecurringJobManager recurring,
    IOptions<JobsOptions> options,
    ILogger<JobsStartup> logger) : IHostedService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);
    private const int MaxAttempts = 120; // 10 minutes

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var jobs = options.Value;
        recurring.AddOrUpdate<SaleExpiryJob>(
            "sales:expire", job => job.RunAsync(CancellationToken.None), jobs.ExpiryCron,
            new RecurringJobOptions { TimeZone = JobsOptions.Berlin });
        recurring.AddOrUpdate<AlertMatchingJob>(
            "alerts:match", job => job.RunAsync(CancellationToken.None), jobs.AlertMatchingCron,
            new RecurringJobOptions { TimeZone = JobsOptions.Berlin });
        recurring.AddOrUpdate<OutboxDispatchJob>(
            "outbox:dispatch", job => job.RunAsync(CancellationToken.None), jobs.OutboxDispatchCron,
            new RecurringJobOptions { TimeZone = JobsOptions.Berlin });
        recurring.AddOrUpdate<ImportScheduleSyncJob>(
            "imports:sync-schedules", job => job.RunAsync(CancellationToken.None), jobs.ScheduleSyncCron,
            new RecurringJobOptions { TimeZone = JobsOptions.Berlin });

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var scope = services.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IImportScheduler>().SyncAsync(cancellationToken);
                logger.LogInformation("Import schedules synced");
                return;
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UndefinedTable && attempt < MaxAttempts)
            {
                if (attempt == 1)
                {
                    logger.LogInformation("Waiting for the API to apply database migrations…");
                }
                await Task.Delay(RetryDelay, cancellationToken);
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
