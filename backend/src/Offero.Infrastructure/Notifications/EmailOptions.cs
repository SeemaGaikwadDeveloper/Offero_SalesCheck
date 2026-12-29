namespace Offero.Infrastructure.Notifications;

/// <summary>SMTP settings (section "Email"). Development uses Mailpit (localhost:1025, no TLS, no login).</summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string SmtpHost { get; set; } = "localhost";

    public int SmtpPort { get; set; } = 1025;

    /// <summary>None, StartTls or SslOnConnect.</summary>
    public string Security { get; set; } = "None";

    public string? Username { get; set; }

    public string? Password { get; set; }
}
