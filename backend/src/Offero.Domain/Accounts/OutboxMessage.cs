namespace Offero.Domain.Accounts;

public enum NotificationKind
{
    NewSale = 1,
    EndingSoon = 2,
    ConfirmEmail = 3,
    ResetPassword = 4,
    AlertsOptIn = 5,
}

public enum OutboxStatus
{
    Pending = 1,
    Sending = 2,
    Sent = 3,
    Failed = 4,
    /// <summary>Not sent on purpose (consent withdrawn, sale gone, alerts switched off).</summary>
    Skipped = 5,
}

/// <summary>
/// Something to e-mail a user. Account mails are one row each; alert items (one per sale) that are
/// due for the same user go out together in one e-mail. <see cref="DedupeKey"/> makes queuing idempotent.
/// </summary>
public sealed class OutboxMessage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public NotificationKind Kind { get; set; }

    public Guid? SaleId { get; set; }

    public string DedupeKey { get; set; } = string.Empty;

    /// <summary>JSON, e.g. the confirmation link of an account mail. Cleared after sending.</summary>
    public string Payload { get; set; } = "{}";

    public OutboxStatus Status { get; set; } = OutboxStatus.Pending;

    public DateTimeOffset ScheduledFor { get; set; }

    public int Attempts { get; set; }

    public string? LastError { get; set; }

    public Guid? MessageId { get; set; }

    public DateTimeOffset? SentAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public bool IsAlertItem => Kind is NotificationKind.NewSale or NotificationKind.EndingSoon;
}
