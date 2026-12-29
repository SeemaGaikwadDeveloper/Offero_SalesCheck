using NetTopologySuite.Geometries;
using Offero.Domain.Common;

namespace Offero.Domain.Accounts;

public enum AlertFrequency
{
    /// <summary>One e-mail as soon as matching sales are found (bundled per run).</summary>
    Instant = 1,
    /// <summary>One e-mail per day at <see cref="AlertPreferences.DigestHour"/> (Berlin time).</summary>
    DailyDigest = 2,
}

/// <summary>What a user wants to hear about, how and how often. Sending also needs a confirmed e-mail and active consent.</summary>
public sealed class AlertPreferences : IHasTimestamps
{
    public Guid UserId { get; set; }

    public bool EmailEnabled { get; set; } = true;

    public bool NotifyNewSales { get; set; } = true;

    public bool NotifyEndingSoon { get; set; } = true;

    public int EndingSoonHours { get; set; } = 24;

    public AlertFrequency Frequency { get; set; } = AlertFrequency.Instant;

    public int DigestHour { get; set; } = 8;

    public int? MinDiscountPct { get; set; }

    public string? HomePostcode { get; set; }

    /// <summary>Centre for store-based matching; null = any store in the city.</summary>
    public Point? HomeLocation { get; set; }

    public int RadiusKm { get; set; } = 10;

    public bool IncludeOnline { get; set; } = true;

    /// <summary>Empty = all categories.</summary>
    public List<Guid> CategoryIds { get; set; } = [];

    /// <summary>Empty = all sale types (stored as their numbers).</summary>
    public List<int> SaleTypes { get; set; } = [];

    public int MaxEmailsPerDay { get; set; } = 3;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
