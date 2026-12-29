using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Offero.Application.Notifications;

namespace Offero.Api.IntegrationTests;

/// <summary>Collects e-mails in memory; tests read links from them like a user would.</summary>
public sealed partial class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    public bool Fail { get; set; }

    public IReadOnlyList<EmailMessage> Sent => _sent.ToList();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (Fail)
        {
            throw new InvalidOperationException("SMTP server unavailable (test).");
        }
        _sent.Enqueue(message);
        return Task.CompletedTask;
    }

    public IReadOnlyList<EmailMessage> To(string address) =>
        _sent.Where(m => string.Equals(m.ToAddress, address, StringComparison.OrdinalIgnoreCase)).ToList();

    /// <summary>The first link in the text part that contains <paramref name="pathPart"/>.</summary>
    public static string Link(EmailMessage message, string pathPart) =>
        Url().Matches(message.TextBody).Select(m => m.Value).FirstOrDefault(u => u.Contains(pathPart, StringComparison.Ordinal))
        ?? throw new InvalidOperationException($"No link with '{pathPart}' in e-mail '{message.Subject}'.");

    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex Url();
}
