using Offero.Domain.Sales;

namespace Offero.Domain.Tests;

public class SaleFingerprintTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 27, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Same_sale_written_differently_has_the_same_fingerprint()
    {
        var a = SaleFingerprint.Compute("nordlicht-mode", "Winter-Sale: bis zu 50 %!", SaleType.Seasonal, Start);
        var b = SaleFingerprint.Compute("Nordlicht-Mode ", "winter sale   bis zu 50", SaleType.Seasonal, Start.AddHours(5));

        a.ShouldBe(b);
        a.Length.ShouldBe(64);
    }

    [Fact]
    public void Different_type_retailer_or_start_day_changes_the_fingerprint()
    {
        var baseline = SaleFingerprint.Compute("r", "Sale", SaleType.Seasonal, Start);

        SaleFingerprint.Compute("r", "Sale", SaleType.Flash, Start).ShouldNotBe(baseline);
        SaleFingerprint.Compute("other", "Sale", SaleType.Seasonal, Start).ShouldNotBe(baseline);
        SaleFingerprint.Compute("r", "Sale", SaleType.Seasonal, Start.AddDays(1)).ShouldNotBe(baseline);
    }

    [Theory]
    [InlineData("Räumungs-Verkauf!!", "räumungs verkauf")]
    [InlineData("  A  b\tC ", "a b c")]
    [InlineData("50 % OFF", "50 off")]
    public void Normalise_keeps_letters_and_digits(string input, string expected) =>
        SaleFingerprint.Normalise(input).ShouldBe(expected);
}
