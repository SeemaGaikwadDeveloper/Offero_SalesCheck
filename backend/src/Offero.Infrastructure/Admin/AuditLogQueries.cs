using Microsoft.EntityFrameworkCore;
using Offero.Application.Admin;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Admin;

internal sealed class AuditLogQueries(OfferoDbContext db) : IAuditLogQueries
{
    public async Task<PagedResult<AuditEntryDto>> ListAsync(AuditLogQuery query, CancellationToken ct)
    {
        var entries = db.AuditLog.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            entries = entries.Where(e => e.EntityType == query.EntityType);
        }
        if (!string.IsNullOrWhiteSpace(query.EntityId))
        {
            entries = entries.Where(e => e.EntityId == query.EntityId);
        }

        var page = Math.Max(1, query.Page ?? 1);
        var pageSize = Math.Clamp(query.PageSize ?? 50, 1, 200);
        var total = await entries.CountAsync(ct);
        var items = await entries.OrderByDescending(e => e.At).ThenByDescending(e => e.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(e => new AuditEntryDto(e.Id, e.At, e.ActorUserId, e.ActorEmail, e.Action, e.EntityType, e.EntityId, e.Changes))
            .ToListAsync(ct);
        return new PagedResult<AuditEntryDto>(items, page, pageSize, total);
    }
}
