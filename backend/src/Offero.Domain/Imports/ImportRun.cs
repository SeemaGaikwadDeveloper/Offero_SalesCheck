using Offero.Domain.Common;

namespace Offero.Domain.Imports;

public enum ImportRunStatus
{
    Running = 1,
    Succeeded = 2,
    /// <summary>Finished, but some items failed.</summary>
    Partial = 3,
    Failed = 4,
}

public enum ImportTrigger
{
    Schedule = 1,
    Manual = 2,
}

public enum ImportItemOutcome
{
    Created = 1,
    Updated = 2,
    Unchanged = 3,
    /// <summary>Exact duplicate of an existing sale (same fingerprint); nothing created.</summary>
    Duplicate = 4,
    /// <summary>Matched a sale that staff rejected or removed; left alone.</summary>
    Skipped = 5,
    Failed = 6,
}

public enum ImportErrorSeverity
{
    Warning = 1,
    Error = 2,
}

/// <summary>One execution of a data source's connector, with counts and a final status.</summary>
public sealed class ImportRun
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid DataSourceId { get; set; }

    public ImportTrigger Trigger { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    public ImportRunStatus Status { get; set; } = ImportRunStatus.Running;

    public int ItemsSeen { get; set; }
    public int ItemsCreated { get; set; }
    public int ItemsUpdated { get; set; }
    public int ItemsUnchanged { get; set; }
    public int ItemsDuplicate { get; set; }
    public int ItemsSkipped { get; set; }
    public int ItemsFailed { get; set; }
    public int SalesExpired { get; set; }

    public string? Message { get; set; }
}

/// <summary>A raw item exactly as the connector delivered it (kept for audit and change detection).</summary>
public sealed class ImportItem
{
    public long Id { get; init; }

    public Guid ImportRunId { get; set; }

    public string ExternalRef { get; set; } = string.Empty;

    public string SourceUrl { get; set; } = string.Empty;

    /// <summary>JSON.</summary>
    public string Payload { get; set; } = "{}";

    public string PayloadHash { get; set; } = string.Empty;

    public ImportItemOutcome Outcome { get; set; }

    public Guid? SaleId { get; set; }

    public DateTimeOffset FetchedAt { get; set; }
}

public sealed class ImportError
{
    public long Id { get; init; }

    public Guid ImportRunId { get; set; }

    public string? ExternalRef { get; set; }

    public ImportErrorSeverity Severity { get; set; } = ImportErrorSeverity.Error;

    /// <summary>Short machine code: compliance, configuration, fetch, invalid-item, save.</summary>
    public string Code { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public DateTimeOffset At { get; set; }
}
