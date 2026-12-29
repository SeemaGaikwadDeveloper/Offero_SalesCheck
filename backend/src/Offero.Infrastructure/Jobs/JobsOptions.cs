namespace Offero.Infrastructure.Jobs;

/// <summary>Background jobs (section "Jobs"). Hangfire stores its state in the "hangfire" schema of the main database.</summary>
public sealed class JobsOptions
{
    public const string SectionName = "Jobs";

    /// <summary>
    /// Off: no Hangfire storage is touched; "run now" executes the import inline in the request
    /// (used by integration tests).
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Concurrent jobs in the worker.</summary>
    public int WorkerCount { get; set; } = 2;

    /// <summary>Cron (Europe/Berlin) of the job that expires ended sales.</summary>
    public string ExpiryCron { get; set; } = "*/15 * * * *";

    /// <summary>Cron of alert matching (new and ending-soon sales); approvals also trigger it at once.</summary>
    public string AlertMatchingCron { get; set; } = "*/5 * * * *";

    /// <summary>Cron of the e-mail dispatcher (every minute).</summary>
    public string OutboxDispatchCron { get; set; } = "* * * * *";

    /// <summary>Cron of the job that re-reads the data sources' schedules (they are also synced on every change).</summary>
    public string ScheduleSyncCron { get; set; } = "*/5 * * * *";

    public static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
}
