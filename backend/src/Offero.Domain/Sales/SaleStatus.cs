namespace Offero.Domain.Sales;

public enum SaleStatus
{
    Draft = 1,
    PendingReview = 2,
    Published = 3,
    Rejected = 4,
    Expired = 5,
    Removed = 6,
}

public static class SaleStatusTransitions
{
    private static readonly Dictionary<SaleStatus, SaleStatus[]> Allowed = new()
    {
        [SaleStatus.Draft] = [SaleStatus.PendingReview, SaleStatus.Removed],
        // PendingReview → Expired: the sale ended (or vanished from its feed) before anyone reviewed it.
        [SaleStatus.PendingReview] = [SaleStatus.Published, SaleStatus.Rejected, SaleStatus.Draft, SaleStatus.Removed, SaleStatus.Expired],
        [SaleStatus.Published] = [SaleStatus.Expired, SaleStatus.Removed, SaleStatus.Draft, SaleStatus.PendingReview],
        [SaleStatus.Rejected] = [SaleStatus.Draft, SaleStatus.Removed],
        [SaleStatus.Expired] = [SaleStatus.Removed],
        [SaleStatus.Removed] = [],
    };

    public static bool CanTransition(SaleStatus from, SaleStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);
}
