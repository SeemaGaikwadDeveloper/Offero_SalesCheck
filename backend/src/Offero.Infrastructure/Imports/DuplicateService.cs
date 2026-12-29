using Microsoft.EntityFrameworkCore;
using Offero.Application.Admin;
using Offero.Application.Common;
using Offero.Application.Imports;
using Offero.Application.Security;
using Offero.Domain.Imports;
using Offero.Domain.Sales;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Imports;

internal sealed class DuplicateService(OfferoDbContext db, ICurrentUser user, TimeProvider time) : IDuplicateService
{
    public async Task<PagedResult<DuplicateCandidateDto>> ListAsync(DuplicateQuery query, CancellationToken ct)
    {
        var page = Math.Max(query.Page ?? 1, 1);
        var pageSize = Math.Clamp(query.PageSize ?? 25, 1, 100);
        var status = EnumParsing.TryParse<DuplicateStatus>(query.Status, out var parsed) ? parsed : DuplicateStatus.Open;
        var candidates = db.DuplicateCandidates.AsNoTracking().Where(d => d.Status == status);

        var total = await candidates.CountAsync(ct);
        var rows = await candidates.OrderByDescending(d => d.CreatedAt).ThenBy(d => d.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResult<DuplicateCandidateDto>(await ToDtosAsync(rows, ct), page, pageSize, total);
    }

    public Task<int> CountOpenAsync(CancellationToken ct) =>
        db.DuplicateCandidates.CountAsync(d => d.Status == DuplicateStatus.Open, ct);

    public async Task<DuplicateCandidateDto> DismissAsync(Guid id, CancellationToken ct)
    {
        var candidate = await LoadOpenAsync(id, ct);
        Resolve(candidate, DuplicateStatus.Dismissed);
        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync([candidate], ct))[0];
    }

    public async Task<DuplicateCandidateDto> MergeAsync(Guid id, MergeDuplicateInput input, CancellationToken ct)
    {
        var candidate = await LoadOpenAsync(id, ct);
        if (input.KeepSaleId != candidate.SaleId && input.KeepSaleId != candidate.CandidateOfSaleId)
        {
            throw new RequestValidationException("keepSaleId", "Choose one of the two sales of this pair.");
        }

        var removeId = input.KeepSaleId == candidate.SaleId ? candidate.CandidateOfSaleId : candidate.SaleId;
        var remove = await db.Sales.AsTracking().FirstAsync(s => s.Id == removeId, ct);
        if (remove.Status != SaleStatus.Removed)
        {
            if (!SaleStatusTransitions.CanTransition(remove.Status, SaleStatus.Removed))
            {
                throw new ConflictException("The duplicate cannot be removed in its current state.");
            }
            remove.ChangeStatus(SaleStatus.Removed, time.GetUtcNow(), user.UserId);
        }
        Resolve(candidate, DuplicateStatus.Merged);

        // Other open pairs involving the removed sale are settled too.
        var related = await db.DuplicateCandidates.AsTracking()
            .Where(d => d.Id != candidate.Id && d.Status == DuplicateStatus.Open && (d.SaleId == removeId || d.CandidateOfSaleId == removeId))
            .ToListAsync(ct);
        foreach (var other in related)
        {
            Resolve(other, DuplicateStatus.Merged);
        }

        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync([candidate], ct))[0];
    }

    private async Task<DuplicateCandidate> LoadOpenAsync(Guid id, CancellationToken ct)
    {
        var candidate = await db.DuplicateCandidates.AsTracking().FirstOrDefaultAsync(d => d.Id == id, ct)
                        ?? throw new NotFoundException("Duplicate candidate", id);
        if (candidate.Status != DuplicateStatus.Open)
        {
            throw new ConflictException("This pair has already been resolved.");
        }
        return candidate;
    }

    private void Resolve(DuplicateCandidate candidate, DuplicateStatus status)
    {
        candidate.Status = status;
        candidate.ResolvedAt = time.GetUtcNow();
        candidate.ResolvedBy = user.UserId;
    }

    private async Task<List<DuplicateCandidateDto>> ToDtosAsync(IReadOnlyList<DuplicateCandidate> rows, CancellationToken ct)
    {
        var ids = rows.SelectMany(r => new[] { r.SaleId, r.CandidateOfSaleId }).Distinct().ToList();
        var sales = await db.Sales.AsNoTracking()
            .Where(s => ids.Contains(s.Id))
            .Select(s => new DuplicateSaleRef(
                s.Id, s.Title, s.RetailerId, s.Retailer.Name, s.Status, s.StartsAt, s.EndsAt, s.DiscountMinPct, s.DiscountMaxPct,
                s.SourceUrl, db.DataSources.Where(d => d.Id == s.DataSourceId).Select(d => d.Name).FirstOrDefault(), s.IsSample))
            .ToDictionaryAsync(s => s.Id, ct);
        return rows.Select(r => new DuplicateCandidateDto(
                r.Id, r.Score, r.Reason, r.Status, r.CreatedAt, r.ResolvedAt, sales[r.SaleId], sales[r.CandidateOfSaleId]))
            .ToList();
    }
}
