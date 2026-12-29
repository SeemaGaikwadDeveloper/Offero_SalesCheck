using Hangfire;
using Hangfire.Storage;
using Microsoft.EntityFrameworkCore;
using Offero.Application.Common;
using Offero.Application.Imports;
using Offero.Application.Notifications;
using Offero.Domain.Imports;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Jobs;

internal sealed class HangfireImportScheduler(
    OfferoDbContext db,
    IBackgroundJobClient jobs,
    IRecurringJobManager recurring,
    JobStorage storage) : IImportScheduler
{
    public const string RecurringPrefix = "import:";

    public async Task<ImportTriggerResult> TriggerAsync(Guid dataSourceId, CancellationToken ct)
    {
        if (!await db.DataSources.AnyAsync(s => s.Id == dataSourceId, ct))
        {
            throw new NotFoundException("Data source", dataSourceId);
        }
        var jobId = jobs.Enqueue<ImportJob>(job => job.RunManualAsync(dataSourceId, CancellationToken.None));
        return new ImportTriggerResult(jobId, null);
    }

    public async Task SyncAsync(CancellationToken ct)
    {
        var sources = await db.DataSources.AsNoTracking()
            .Select(s => new { s.Id, s.IsEnabled, s.ScheduleCron })
            .ToListAsync(ct);

        var wanted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var source in sources.Where(s => s.IsEnabled && CronSchedule.IsValid(s.ScheduleCron)))
        {
            var id = RecurringPrefix + source.Id;
            var sourceId = source.Id;
            recurring.AddOrUpdate<ImportJob>(
                id,
                job => job.RunScheduledAsync(sourceId, CancellationToken.None),
                source.ScheduleCron!,
                new RecurringJobOptions { TimeZone = JobsOptions.Berlin });
            wanted.Add(id);
        }

        using var connection = storage.GetConnection();
        foreach (var job in connection.GetRecurringJobs())
        {
            if (job.Id.StartsWith(RecurringPrefix, StringComparison.Ordinal) && !wanted.Contains(job.Id))
            {
                recurring.RemoveIfExists(job.Id);
            }
        }
    }
}

/// <summary>Background jobs switched off (tests): runs execute inline, there is no schedule.</summary>
internal sealed class InlineImportScheduler(IImportPipeline pipeline) : IImportScheduler
{
    public async Task<ImportTriggerResult> TriggerAsync(Guid dataSourceId, CancellationToken ct) =>
        new(null, await pipeline.RunAsync(dataSourceId, ImportTrigger.Manual, ct));

    public Task SyncAsync(CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Queues alert matching right away (e.g. after a sale was approved) instead of waiting for the next schedule.</summary>
internal sealed class HangfireAlertTrigger(IBackgroundJobClient jobs) : IAlertTrigger
{
    public void SalesMayHaveChanged() => jobs.Enqueue<AlertMatchingJob>(job => job.RunAsync(CancellationToken.None));
}

/// <summary>Background jobs switched off (tests): matching runs only when called explicitly.</summary>
internal sealed class NoAlertTrigger : IAlertTrigger
{
    public void SalesMayHaveChanged() { }
}
