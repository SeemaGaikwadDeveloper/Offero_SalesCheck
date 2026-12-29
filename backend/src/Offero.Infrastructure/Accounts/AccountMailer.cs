using System.Text.Json;
using Microsoft.Extensions.Options;
using Offero.Application.Accounts;
using Offero.Application.Notifications;
using Offero.Domain.Accounts;
using Offero.Infrastructure.Identity;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Accounts;

/// <summary>Puts account e-mails into the outbox; the worker sends them within a minute.</summary>
internal sealed class AccountMailer(OfferoDbContext db, IOptions<NotificationOptions> options, TimeProvider time) : IAccountMailer
{
    public Task QueueEmailConfirmationAsync(Guid userId, string token, CancellationToken ct) =>
        QueueAsync(userId, NotificationKind.ConfirmEmail,
            options.Value.WebUrl($"/account/confirm?userId={userId}&token={IdentityTokens.Encode(token)}"), ct);

    public Task QueuePasswordResetAsync(Guid userId, string token, CancellationToken ct) =>
        QueueAsync(userId, NotificationKind.ResetPassword,
            options.Value.WebUrl($"/reset-password?userId={userId}&token={IdentityTokens.Encode(token)}"), ct);

    internal static OutboxMessage AccountMail(Guid userId, NotificationKind kind, string link, DateTimeOffset now)
    {
        var message = new OutboxMessage
        {
            UserId = userId,
            Kind = kind,
            Payload = JsonSerializer.Serialize(new { link }),
            ScheduledFor = now,
            CreatedAt = now,
        };
        message.DedupeKey = $"{kind}:{message.Id}";
        return message;
    }

    private async Task QueueAsync(Guid userId, NotificationKind kind, string link, CancellationToken ct)
    {
        db.Outbox.Add(AccountMail(userId, kind, link, time.GetUtcNow()));
        await db.SaveChangesAsync(ct);
    }
}
