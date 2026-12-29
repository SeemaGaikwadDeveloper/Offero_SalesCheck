using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Offero.Application.Admin;
using Offero.Application.Common;
using Offero.Application.Imports;
using Offero.Domain.Imports;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Imports;

internal sealed class ImportRunQueries(OfferoDbContext db) : IImportRunQueries
{
    private const int MaxItemsInDetail = 200;

    public async Task<PagedResult<ImportRunListItem>> ListAsync(ImportRunQuery query, CancellationToken ct)
    {
        var page = Math.Max(query.Page ?? 1, 1);
        var pageSize = Math.Clamp(query.PageSize ?? 25, 1, 100);
        var runs = db.ImportRuns.AsNoTracking();
        if (query.DataSourceId is { } sourceId)
        {
            runs = runs.Where(r => r.DataSourceId == sourceId);
        }
        if (EnumParsing.TryParse<ImportRunStatus>(query.Status, out var status))
        {
            runs = runs.Where(r => r.Status == status);
        }

        var total = await runs.CountAsync(ct);
        var items = await Project(runs.OrderByDescending(r => r.StartedAt).ThenBy(r => r.Id).Skip((page - 1) * pageSize).Take(pageSize))
            .ToListAsync(ct);
        return new PagedResult<ImportRunListItem>(items, page, pageSize, total);
    }

    public async Task<ImportRunDetail> GetAsync(Guid id, CancellationToken ct)
    {
        var run = await Project(db.ImportRuns.AsNoTracking().Where(r => r.Id == id)).FirstOrDefaultAsync(ct)
                  ?? throw new NotFoundException("Import run", id);

        var items = await db.ImportItems.AsNoTracking()
            .Where(i => i.ImportRunId == id)
            .OrderBy(i => i.Id)
            .Take(MaxItemsInDetail)
            .Select(i => new
            {
                i.Id, i.ExternalRef, i.SourceUrl, i.Outcome, i.SaleId, i.FetchedAt, i.Payload,
                SaleTitle = db.Sales.Where(s => s.Id == i.SaleId).Select(s => s.Title).FirstOrDefault(),
            })
            .ToListAsync(ct);
        var errors = await db.ImportErrors.AsNoTracking()
            .Where(e => e.ImportRunId == id)
            .OrderBy(e => e.Id)
            .Select(e => new ImportErrorDto(e.Id, e.ExternalRef, e.Severity, e.Code, e.Message, e.At))
            .ToListAsync(ct);

        return new ImportRunDetail(
            run,
            items.Select(i => new ImportItemDto(i.Id, i.ExternalRef, i.SourceUrl, i.Outcome, i.SaleId, i.SaleTitle, i.FetchedAt, Parse(i.Payload))).ToList(),
            errors);
    }

    private IQueryable<ImportRunListItem> Project(IQueryable<ImportRun> runs) =>
        runs.Select(r => new ImportRunListItem(
            r.Id, r.DataSourceId,
            db.DataSources.Where(s => s.Id == r.DataSourceId).Select(s => s.Name).FirstOrDefault() ?? "",
            r.Trigger, r.Status, r.StartedAt, r.FinishedAt, r.ItemsSeen, r.ItemsCreated, r.ItemsUpdated, r.ItemsUnchanged,
            r.ItemsDuplicate, r.ItemsSkipped, r.ItemsFailed, r.SalesExpired, r.Message));

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
