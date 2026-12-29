namespace Offero.Application.Notifications;

/// <summary>E-mail and alert settings (section "Notifications").</summary>
public sealed class NotificationOptions
{
    public const string SectionName = "Notifications";

    /// <summary>Public address of the web app; links in e-mails point here (the API is reached under /api).</summary>
    public string PublicWebUrl { get; set; } = "http://localhost:5173";

    public string SenderAddress { get; set; } = "alerts@offero.local";

    public string SenderName { get; set; } = "Offero";

    /// <summary>
    /// Secret (≥ 32 random characters) for unsubscribe links and IP hashes. Always required; never in the repository
    /// (.env / user secrets in development, the host's secret store in production). Changing it invalidates old unsubscribe links.
    /// </summary>
    public string TokenSigningKey { get; set; } = string.Empty;

    /// <summary>Version of the privacy text a consent refers to; stored with every consent record.</summary>
    public string PolicyVersion { get; set; } = "2026-12-email-alerts-v1";

    /// <summary>How long the double opt-in link stays valid.</summary>
    public int OptInTokenHours { get; set; } = 48;

    /// <summary>Only sales published within this window count as "new" for alerts (no flood after downtime).</summary>
    public int NewSaleWindowHours { get; set; } = 48;

    /// <summary>Look-ahead of the "ending soon" check (the largest per-user setting).</summary>
    public int EndingSoonMaxHours { get; set; } = 72;

    public string WebUrl(string pathAndQuery) => PublicWebUrl.TrimEnd('/') + pathAndQuery;
}

/// <summary>A message ready to send. Bodies are complete documents; the sender only transports them.</summary>
public sealed record EmailMessage(
    string ToAddress,
    string? ToName,
    string Subject,
    string HtmlBody,
    string TextBody,
    IReadOnlyDictionary<string, string> Headers);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>Client details stored with consent decisions (the IP only as a salted hash).</summary>
public sealed record ClientInfo(string? IpAddress, string? UserAgent);

/// <summary>Tells the background jobs that alerts may be due (e.g. a sale was just published).</summary>
public interface IAlertTrigger
{
    void SalesMayHaveChanged();
}
