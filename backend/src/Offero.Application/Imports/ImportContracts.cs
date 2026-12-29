using System.Text.Json;
using Offero.Application.Admin;
using Offero.Domain.Imports;
using Offero.Domain.Sales;

namespace Offero.Application.Imports;

// ------------------------------------------------------------------ data sources

/// <summary>
/// Create/update a data source. Configuration: connector settings (JSON object, schema at GET /admin/connectors).
/// ScheduleCron: 5-field cron in Europe/Berlin time, null = manual runs only.
/// TermsReviewed: an admin confirms the source's terms (and robots.txt where relevant) allow this use.
/// </summary>
public sealed record DataSourceInput(
    string Name,
    string ConnectorType,
    Guid RetailerId,
    JsonElement Configuration,
    string? ScheduleCron,
    bool IsEnabled,
    bool AutoPublish,
    bool ExpireWhenMissing,
    bool TermsReviewed,
    string? TermsNotes);

public sealed record DataSourceListItem(
    Guid Id,
    string Name,
    string ConnectorType,
    Guid RetailerId,
    string RetailerName,
    bool IsEnabled,
    bool AutoPublish,
    string? ScheduleCron,
    bool IsSample,
    DateTimeOffset? TermsReviewedAt,
    DateTimeOffset? LastRunAt,
    DateTimeOffset? LastSuccessAt,
    ImportRunStatus? LastRunStatus);

/// <summary>A data source. ComplianceOk is false when the connector needs a terms review that has not been recorded: runs are refused.</summary>
public sealed record DataSourceDetail(
    Guid Id,
    string Name,
    string ConnectorType,
    Guid RetailerId,
    string RetailerName,
    JsonElement Configuration,
    string? ScheduleCron,
    bool IsEnabled,
    bool AutoPublish,
    bool ExpireWhenMissing,
    DateTimeOffset? TermsReviewedAt,
    string? TermsReviewedByEmail,
    string? TermsNotes,
    bool ComplianceOk,
    bool IsSample,
    DateTimeOffset? LastRunAt,
    DateTimeOffset? LastSuccessAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record ConnectorInfo(
    string Type,
    string DisplayName,
    IReadOnlyList<string> Capabilities,
    JsonElement ConfigurationSchema,
    JsonElement ExampleConfiguration);

public interface IDataSourceService
{
    IReadOnlyList<ConnectorInfo> ListConnectors();

    Task<IReadOnlyList<DataSourceListItem>> ListAsync(CancellationToken ct);

    Task<DataSourceDetail> GetAsync(Guid id, CancellationToken ct);

    Task<DataSourceDetail> CreateAsync(DataSourceInput input, CancellationToken ct);

    Task<DataSourceDetail> UpdateAsync(Guid id, DataSourceInput input, CancellationToken ct);

    Task DeleteAsync(Guid id, CancellationToken ct);
}

// ------------------------------------------------------------------ runs

public sealed class ImportRunQuery
{
    public Guid? DataSourceId { get; set; }
    public string? Status { get; set; }
    public int? Page { get; set; }
    public int? PageSize { get; set; }
}

public sealed record ImportRunListItem(
    Guid Id,
    Guid DataSourceId,
    string DataSourceName,
    ImportTrigger Trigger,
    ImportRunStatus Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt,
    int ItemsSeen,
    int ItemsCreated,
    int ItemsUpdated,
    int ItemsUnchanged,
    int ItemsDuplicate,
    int ItemsSkipped,
    int ItemsFailed,
    int SalesExpired,
    string? Message);

public sealed record ImportItemDto(
    long Id, string ExternalRef, string SourceUrl, ImportItemOutcome Outcome, Guid? SaleId, string? SaleTitle,
    DateTimeOffset FetchedAt, JsonElement Payload);

public sealed record ImportErrorDto(long Id, string? ExternalRef, ImportErrorSeverity Severity, string Code, string Message, DateTimeOffset At);

public sealed record ImportRunDetail(ImportRunListItem Run, IReadOnlyList<ImportItemDto> Items, IReadOnlyList<ImportErrorDto> Errors);

public interface IImportRunQueries
{
    Task<PagedResult<ImportRunListItem>> ListAsync(ImportRunQuery query, CancellationToken ct);

    Task<ImportRunDetail> GetAsync(Guid id, CancellationToken ct);
}

/// <summary>Runs one data source's connector and stores the result. Used by the job and by tests.</summary>
public interface IImportPipeline
{
    /// <returns>The id of the import run (also when the run failed).</returns>
    Task<Guid> RunAsync(Guid dataSourceId, ImportTrigger trigger, CancellationToken ct);
}

/// <param name="JobId">Background job id, when the run was queued.</param>
/// <param name="RunId">Import run id, when the run already happened (background jobs disabled).</param>
public sealed record ImportTriggerResult(string? JobId, Guid? RunId);

/// <summary>Queues runs and keeps the recurring schedule in step with the data sources.</summary>
public interface IImportScheduler
{
    Task<ImportTriggerResult> TriggerAsync(Guid dataSourceId, CancellationToken ct);

    /// <summary>Creates, updates or removes the recurring import job of every data source.</summary>
    Task SyncAsync(CancellationToken ct);
}

// ------------------------------------------------------------------ duplicates

public sealed class DuplicateQuery
{
    public string? Status { get; set; }
    public int? Page { get; set; }
    public int? PageSize { get; set; }
}

public sealed record DuplicateSaleRef(
    Guid Id, string Title, Guid RetailerId, string RetailerName, SaleStatus Status, DateTimeOffset StartsAt, DateTimeOffset? EndsAt,
    int? DiscountMinPct, int? DiscountMaxPct, string SourceUrl, string? DataSourceName, bool IsSample);

public sealed record DuplicateCandidateDto(
    Guid Id, double Score, string Reason, DuplicateStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? ResolvedAt,
    DuplicateSaleRef Sale, DuplicateSaleRef Existing);

/// <param name="KeepSaleId">The sale to keep; the other one of the pair is removed.</param>
public sealed record MergeDuplicateInput(Guid KeepSaleId);

public interface IDuplicateService
{
    Task<PagedResult<DuplicateCandidateDto>> ListAsync(DuplicateQuery query, CancellationToken ct);

    Task<int> CountOpenAsync(CancellationToken ct);

    Task<DuplicateCandidateDto> DismissAsync(Guid id, CancellationToken ct);

    Task<DuplicateCandidateDto> MergeAsync(Guid id, MergeDuplicateInput input, CancellationToken ct);
}
