using Offero.Domain.Sales;

namespace Offero.Domain.Tests;

public class ReviewWorkflowTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Rejection_keeps_the_note_and_publishing_clears_it()
    {
        var sale = new Sale();
        sale.ChangeStatus(SaleStatus.PendingReview, Now);
        sale.ChangeStatus(SaleStatus.Rejected, Now, note: "Source link is broken");
        sale.ReviewNote.ShouldBe("Source link is broken");

        sale.ChangeStatus(SaleStatus.Draft, Now);
        sale.ChangeStatus(SaleStatus.PendingReview, Now);
        sale.ChangeStatus(SaleStatus.Published, Now);
        sale.ReviewNote.ShouldBeNull();
    }

    [Fact]
    public void Published_sale_can_go_back_to_review() =>
        SaleStatusTransitions.CanTransition(SaleStatus.Published, SaleStatus.PendingReview).ShouldBeTrue();
}
