using Offero.Domain.Sales;

namespace Offero.Domain.Tests;

public class SaleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

    private static Sale Published(DateTimeOffset startsAt, DateTimeOffset? endsAt)
    {
        var sale = new Sale { StartsAt = startsAt, EndsAt = endsAt };
        sale.ChangeStatus(SaleStatus.PendingReview, Now);
        sale.ChangeStatus(SaleStatus.Published, Now);
        return sale;
    }

    [Fact]
    public void Published_sale_within_validity_is_visible() =>
        Published(Now.AddDays(-1), Now.AddDays(1)).IsVisibleAt(Now).ShouldBeTrue();

    [Fact]
    public void Sale_without_end_date_stays_visible() =>
        Published(Now.AddDays(-1), null).IsVisibleAt(Now.AddYears(1)).ShouldBeTrue();

    [Fact]
    public void Future_and_ended_sales_are_not_visible()
    {
        Published(Now.AddDays(1), Now.AddDays(3)).IsVisibleAt(Now).ShouldBeFalse();
        Published(Now.AddDays(-3), Now.AddDays(-1)).IsVisibleAt(Now).ShouldBeFalse();
    }

    [Fact]
    public void Draft_sale_is_not_visible() =>
        new Sale { StartsAt = Now.AddDays(-1) }.IsVisibleAt(Now).ShouldBeFalse();

    [Fact]
    public void Publishing_records_time_and_actor()
    {
        var actor = Guid.NewGuid();
        var sale = new Sale();
        sale.ChangeStatus(SaleStatus.PendingReview, Now);
        sale.ChangeStatus(SaleStatus.Published, Now, actor);

        sale.PublishedAt.ShouldBe(Now);
        sale.PublishedBy.ShouldBe(actor);
    }

    [Fact]
    public void Draft_cannot_be_published_without_review() =>
        Should.Throw<InvalidOperationException>(() => new Sale().ChangeStatus(SaleStatus.Published, Now));

    [Theory]
    [InlineData(20, 50)]
    [InlineData(null, 50)]
    [InlineData(30, null)]
    [InlineData(null, null)]
    [InlineData(0, 100)]
    public void Valid_discounts_are_accepted(int? min, int? max)
    {
        var sale = new Sale();
        sale.SetDiscount(min, max, "  ");

        sale.DiscountMinPct.ShouldBe(min);
        sale.DiscountMaxPct.ShouldBe(max);
        sale.DiscountText.ShouldBeNull();
    }

    [Theory]
    [InlineData(-1, 50)]
    [InlineData(10, 101)]
    [InlineData(60, 50)]
    public void Invalid_discounts_are_rejected(int? min, int? max) =>
        Should.Throw<ArgumentException>(() => new Sale().SetDiscount(min, max, null));
}
