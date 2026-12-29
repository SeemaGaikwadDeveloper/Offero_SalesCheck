using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Offero.Application.Imports;
using Offero.Domain.Imports;
using Offero.Domain.Sales;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Jobs;

/// <summary>Hangfire entry point for imports. No automatic retries: a failed run is visible in the import log and runs again on schedule.</summary>
public sealed class ImportJob(IImportPipeline pipeline)
{
    [AutomaticRetry(Attempts = 0)]
    [JobDisplayName("Scheduled import {0}")]
    public Task RunScheduledAsync(Guid dataSourceId, CancellationToken cancellationToken) =>
        pipeline.RunAsync(dataSourceId, ImportTrigger.Schedule, cancellationToken);

    [AutomaticRetry(Attempts = 0)]
    [JobDisplayName("Manual import {0}")]
    public Task RunManualAsync(Guid dataSourceId, CancellationToken cancellationToken) =>
        pipeline.RunAsync(dataSourceId, ImportTrigger.Manual, cancellationToken);
}

/// <summary>Marks published (or still unreviewed) sales whose end date has passed as expired.</summary>
public sealed class SaleExpiryJob(OfferoDbContext db, TimeProvider time, ILogger<SaleExpiryJob> logger)
{
    private const int BatchSize = 500;

    [AutomaticRetry(Attempts = 2)]
    [JobDisplayName("Expire ended sales")]
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        db.SystemActor = "job:expiry";
        var total = 0;
        while (true)
        {
            var ended = await db.Sales.AsTracking()
                .Where(s => (s.Status == SaleStatus.Published || s.Status == SaleStatus.PendingReview) && s.EndsAt != null && s.EndsAt <= now)
                .OrderBy(s => s.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);
            foreach (var sale in ended)
            {
                sale.ChangeStatus(SaleStatus.Expired, now);
            }
            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();
            total += ended.Count;
            if (ended.Count < BatchSize)
            {
                break;
            }
        }
        if (total > 0)
        {
            logger.LogInformation("Expired {Count} ended sales", total);
        }
        return total;
    }
}

/// <summary>Keeps the recurring import jobs in step with the data sources (safety net; changes also sync immediately).</summary>
public sealed class ImportScheduleSyncJob(IImportScheduler scheduler)
{
    [AutomaticRetry(Attempts = 0)]
    [JobDisplayName("Sync import schedules")]
    public Task RunAsync(CancellationToken cancellationToken) => scheduler.SyncAsync(cancellationToken);
}
