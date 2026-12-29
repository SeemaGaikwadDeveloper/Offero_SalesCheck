using Offero.Application.Common;
using Offero.Application.Notifications;
using Offero.Domain.Accounts;
using Offero.Domain.Sales;

namespace Offero.Application.Accounts;

// ------------------------------------------------------------------ requests

public sealed record RegisterRequest(string Email, string Password, string? DisplayName, string PreferredLocale);

public sealed record ConfirmEmailRequest(Guid UserId, string Token);

public sealed record EmailRequest(string Email);

public sealed record ResetPasswordRequest(Guid UserId, string Token, string NewPassword);

public sealed record UpdateProfileRequest(string? DisplayName, string PreferredLocale);

public sealed record DeleteAccountRequest(string Password);

public sealed record ConsentRequest(bool Granted);

public sealed record OptInConfirmRequest(string Token);

public sealed record AlertPreferencesInput(
    bool EmailEnabled,
    bool NotifyNewSales,
    bool NotifyEndingSoon,
    int EndingSoonHours,
    AlertFrequency Frequency,
    int DigestHour,
    int? MinDiscountPct,
    string? HomePostcode,
    int RadiusKm,
    bool IncludeOnline,
    IReadOnlyList<Guid>? CategoryIds,
    IReadOnlyList<SaleType>? SaleTypes,
    int MaxEmailsPerDay);

// ------------------------------------------------------------------ responses

public enum FavouriteKind
{
    Retailers = 1,
    Brands = 2,
    Stores = 3,
}

public sealed record FavouriteStoreDto(Guid Id, string Name, Guid RetailerId, string RetailerName, string Street, string? HouseNumber, string Postcode);

public sealed record FavouritesDto(IReadOnlyList<NamedRef> Retailers, IReadOnlyList<NamedRef> Brands, IReadOnlyList<FavouriteStoreDto> Stores);

public enum AlertConsentState
{
    /// <summary>No consent (never given or withdrawn).</summary>
    None = 1,
    /// <summary>Opt-in e-mail sent, link not clicked yet.</summary>
    Pending = 2,
    Active = 3,
}

/// <summary>Alert settings of a user. CanReceive: e-mail confirmed, consent active and e-mails switched on, so alerts will be sent.</summary>
public sealed record AlertSettingsDto(
    AlertPreferencesInput Preferences,
    bool EmailConfirmed,
    AlertConsentState Consent,
    DateTimeOffset? ConsentSince,
    bool CanReceive);

public sealed record ConsentDto(ConsentPurpose Purpose, bool Granted, ConsentSource Source, string PolicyVersion, DateTimeOffset CreatedAt);

public sealed record UnsubscribeInfo(string MaskedEmail, bool Subscribed);

// ------------------------------------------------------------------ services

public interface IAccountService
{
    Task<FavouritesDto> GetFavouritesAsync(Guid userId, CancellationToken ct);

    Task AddFavouriteAsync(Guid userId, FavouriteKind kind, Guid id, CancellationToken ct);

    Task RemoveFavouriteAsync(Guid userId, FavouriteKind kind, Guid id, CancellationToken ct);

    Task<AlertSettingsDto> GetAlertSettingsAsync(Guid userId, CancellationToken ct);

    Task<AlertSettingsDto> UpdateAlertPreferencesAsync(Guid userId, AlertPreferencesInput input, CancellationToken ct);

    Task<IReadOnlyList<ConsentDto>> GetConsentsAsync(Guid userId, CancellationToken ct);

    /// <summary>Grant starts the double opt-in (e-mail with a confirmation link); withdraw takes effect at once.</summary>
    Task<AlertSettingsDto> SetAlertsConsentAsync(Guid userId, bool granted, ClientInfo client, CancellationToken ct);

    /// <summary>Confirms a double opt-in link. False when the token is unknown, used or expired.</summary>
    Task<bool> ConfirmOptInAsync(string token, ClientInfo client, CancellationToken ct);

    /// <summary>Everything stored about the user (GDPR Art. 15/20).</summary>
    Task<object> ExportAsync(Guid userId, CancellationToken ct);

    /// <summary>Deletes the account and its data; consent records stay de-linked as proof.</summary>
    Task DeleteAsync(Guid userId, ClientInfo client, CancellationToken ct);
}

/// <summary>Queues account e-mails (sent by the worker).</summary>
public interface IAccountMailer
{
    Task QueueEmailConfirmationAsync(Guid userId, string token, CancellationToken ct);

    Task QueuePasswordResetAsync(Guid userId, string token, CancellationToken ct);
}

public interface IUnsubscribeService
{
    /// <summary>Signed link token for alert e-mails (does not expire; it only ever turns e-mails off).</summary>
    string CreateToken(Guid userId);

    Task<UnsubscribeInfo?> GetInfoAsync(string token, CancellationToken ct);

    /// <summary>Withdraws the e-mail alert consent. False when the token is invalid.</summary>
    Task<bool> UnsubscribeAsync(string token, ClientInfo client, CancellationToken ct);
}
