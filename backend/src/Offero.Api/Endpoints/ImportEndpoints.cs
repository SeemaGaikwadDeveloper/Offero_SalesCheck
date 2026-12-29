using Offero.Api.Hosting;
using Offero.Application.Imports;
using Offero.Application.Security;

namespace Offero.Api.Endpoints;

/// <summary>Data sources, import runs and duplicate review (part of the /admin group).</summary>
internal static class ImportEndpoints
{
    public static void MapImportEndpoints(this RouteGroupBuilder admin)
    {
        admin.MapGet("/connectors", (IDataSourceService s) => TypedResults.Ok(s.ListConnectors()))
            .WithName("AdminListConnectors")
            .WithSummary("Available connector types with their configuration schema.");

        var sources = admin.MapGroup("/data-sources");
        sources.MapGet("", async (IDataSourceService s, CancellationToken ct) => TypedResults.Ok(await s.ListAsync(ct)))
            .WithName("AdminListDataSources");
        sources.MapGet("/{id:guid}", async (Guid id, IDataSourceService s, CancellationToken ct) => TypedResults.Ok(await s.GetAsync(id, ct)))
            .WithName("AdminGetDataSource");
        sources.MapPost("", async (DataSourceInput input, IDataSourceService s, CancellationToken ct) =>
            {
                var created = await s.CreateAsync(input, ct);
                return TypedResults.Created($"/api/v1/admin/data-sources/{created.Id}", created);
            })
            .Validate<DataSourceInput>().RequireAuthorization(Policies.Admin).WithName("AdminCreateDataSource");
        sources.MapPut("/{id:guid}", async (Guid id, DataSourceInput input, IDataSourceService s, CancellationToken ct) =>
                TypedResults.Ok(await s.UpdateAsync(id, input, ct)))
            .Validate<DataSourceInput>().RequireAuthorization(Policies.Admin).WithName("AdminUpdateDataSource");
        sources.MapDelete("/{id:guid}", async (Guid id, IDataSourceService s, CancellationToken ct) =>
            {
                await s.DeleteAsync(id, ct);
                return TypedResults.NoContent();
            })
            .RequireAuthorization(Policies.Admin).WithName("AdminDeleteDataSource")
            .WithSummary("Delete a source and its run history. Imported sales are kept.");
        sources.MapPost("/{id:guid}/run", async (Guid id, IImportScheduler scheduler, CancellationToken ct) =>
            {
                var result = await scheduler.TriggerAsync(id, ct);
                return TypedResults.Accepted(result.RunId is { } runId ? $"/api/v1/admin/import-runs/{runId}" : null, result);
            })
            .RequireAuthorization(Policies.Admin).WithName("AdminRunDataSource")
            .WithSummary("Queue an import now. The result appears in the import runs.");

        var runs = admin.MapGroup("/import-runs");
        runs.MapGet("", async ([AsParameters] ImportRunQuery query, IImportRunQueries q, CancellationToken ct) =>
            TypedResults.Ok(await q.ListAsync(query, ct))).WithName("AdminListImportRuns");
        runs.MapGet("/{id:guid}", async (Guid id, IImportRunQueries q, CancellationToken ct) =>
            TypedResults.Ok(await q.GetAsync(id, ct))).WithName("AdminGetImportRun")
            .WithSummary("A run with its raw items (first 200) and errors.");

        var duplicates = admin.MapGroup("/duplicates");
        duplicates.MapGet("", async ([AsParameters] DuplicateQuery query, IDuplicateService s, CancellationToken ct) =>
            TypedResults.Ok(await s.ListAsync(query, ct))).WithName("AdminListDuplicates");
        duplicates.MapGet("/count", async (IDuplicateService s, CancellationToken ct) =>
            TypedResults.Ok(new { open = await s.CountOpenAsync(ct) })).WithName("AdminCountDuplicates");
        duplicates.MapPost("/{id:guid}/dismiss", async (Guid id, IDuplicateService s, CancellationToken ct) =>
            TypedResults.Ok(await s.DismissAsync(id, ct))).WithName("AdminDismissDuplicate")
            .WithSummary("Not a duplicate: both sales stay.");
        duplicates.MapPost("/{id:guid}/merge", async (Guid id, MergeDuplicateInput input, IDuplicateService s, CancellationToken ct) =>
                TypedResults.Ok(await s.MergeAsync(id, input, ct)))
            .Validate<MergeDuplicateInput>().RequireAuthorization(Policies.Admin).WithName("AdminMergeDuplicate")
            .WithSummary("Keep one sale of the pair and remove the other.");
    }
}
