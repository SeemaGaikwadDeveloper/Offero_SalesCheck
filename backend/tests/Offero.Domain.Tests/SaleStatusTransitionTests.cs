using Offero.Domain.Sales;

namespace Offero.Domain.Tests;

public class SaleStatusTransitionTests
{
    [Theory]
    [InlineData(SaleStatus.Draft, SaleStatus.PendingReview)]
    [InlineData(SaleStatus.PendingReview, SaleStatus.Published)]
    [InlineData(SaleStatus.PendingReview, SaleStatus.Rejected)]
    [InlineData(SaleStatus.Published, SaleStatus.Expired)]
    [InlineData(SaleStatus.Published, SaleStatus.Removed)]
    [InlineData(SaleStatus.PendingReview, SaleStatus.Expired)] // ended or left its feed before review
    public void Allowed_transitions(SaleStatus from, SaleStatus to) =>
        SaleStatusTransitions.CanTransition(from, to).ShouldBeTrue();

    [Theory]
    [InlineData(SaleStatus.Draft, SaleStatus.Published)]      // must be reviewed first
    [InlineData(SaleStatus.Expired, SaleStatus.Published)]    // expired sales are not revived
    [InlineData(SaleStatus.Removed, SaleStatus.Draft)]        // removal is final
    [InlineData(SaleStatus.Rejected, SaleStatus.Published)]
    public void Forbidden_transitions(SaleStatus from, SaleStatus to) =>
        SaleStatusTransitions.CanTransition(from, to).ShouldBeFalse();

    [Fact]
    public void Every_status_has_a_transition_entry()
    {
        foreach (var status in Enum.GetValues<SaleStatus>())
        {
            Should.NotThrow(() => SaleStatusTransitions.CanTransition(status, SaleStatus.Removed));
        }
    }
}
