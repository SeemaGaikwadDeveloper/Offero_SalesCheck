namespace Offero.Domain.Imports;

public enum DuplicateStatus
{
    Open = 1,
    /// <summary>Confirmed duplicate: one of the two sales was removed.</summary>
    Merged = 2,
    /// <summary>Not a duplicate; both sales stay.</summary>
    Dismissed = 3,
}

/// <summary>
/// A possible duplicate found by fuzzy matching (similar title, same retailer, overlapping dates).
/// Exact duplicates (same fingerprint) are never created in the first place.
/// </summary>
public sealed class DuplicateCandidate
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    /// <summary>The newer sale (usually just imported).</summary>
    public Guid SaleId { get; set; }

    /// <summary>The existing sale it resembles.</summary>
    public Guid CandidateOfSaleId { get; set; }

    /// <summary>Trigram similarity of the titles, 0–1.</summary>
    public double Score { get; set; }

    public string Reason { get; set; } = string.Empty;

    public DuplicateStatus Status { get; set; } = DuplicateStatus.Open;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? ResolvedAt { get; set; }

    public Guid? ResolvedBy { get; set; }
}
