namespace Offero.Domain.Sales;

public static class Discount
{
    /// <summary>Validates a discount range in percent ("20–50 %" or "up to 50 %").</summary>
    public static void EnsureValid(int? minPct, int? maxPct)
    {
        if (minPct is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(minPct), minPct, "Discount must be between 0 and 100 %.");
        }
        if (maxPct is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(maxPct), maxPct, "Discount must be between 0 and 100 %.");
        }
        if (minPct is not null && maxPct is not null && minPct > maxPct)
        {
            throw new ArgumentException("Minimum discount cannot exceed maximum discount.", nameof(minPct));
        }
    }
}
