namespace Offero.Domain.Accounts;

public enum ConsentPurpose
{
    EmailAlerts = 1,
}

public enum ConsentSource
{
    /// <summary>Changed in the account settings (withdrawals; grants always go through double opt-in).</summary>
    Settings = 1,
    /// <summary>Confirmed by clicking the link in the opt-in e-mail.</summary>
    DoubleOptIn = 2,
    /// <summary>Withdrawn with the unsubscribe link of an alert e-mail.</summary>
    UnsubscribeLink = 3,
    /// <summary>Withdrawn because the account was deleted.</summary>
    AccountDeletion = 4,
}

/// <summary>
/// Append-only proof of consent decisions. The latest row per user and purpose is the current state.
/// When an account is deleted the row stays, de-linked from the user (<see cref="UserId"/> null) but
/// still identifiable through the pseudonymous <see cref="SubjectId"/>.
/// </summary>
public sealed class Consent
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid? UserId { get; set; }

    public Guid SubjectId { get; set; }

    public ConsentPurpose Purpose { get; set; }

    public bool Granted { get; set; }

    public string PolicyVersion { get; set; } = string.Empty;

    public ConsentSource Source { get; set; }

    /// <summary>SHA-256 of the client IP with a secret salt; never the IP itself.</summary>
    public string? IpHash { get; set; }

    public string? UserAgent { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Single-use token sent in the double opt-in e-mail. Only its hash is stored.</summary>
public sealed class EmailOptInToken
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public ConsentPurpose Purpose { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? ConfirmedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
