using Microsoft.EntityFrameworkCore;
using Offero.Application.Accounts;
using Offero.Application.Notifications;
using Offero.Domain.Accounts;
using Offero.Infrastructure.Notifications;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Accounts;

internal sealed class UnsubscribeService(OfferoDbContext db, NotificationSecrets secrets, AccountService accounts, TimeProvider time)
    : IUnsubscribeService
{
    public string CreateToken(Guid userId) => secrets.CreateUnsubscribeToken(userId);

    public async Task<UnsubscribeInfo?> GetInfoAsync(string token, CancellationToken ct)
    {
        if (!secrets.TryReadUnsubscribeToken(token, out var userId))
        {
            return null;
        }
        var email = await db.Users.Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync(ct);
        return email is null ? null : new UnsubscribeInfo(Mask(email), await IsSubscribedAsync(userId, ct));
    }

    public async Task<bool> UnsubscribeAsync(string token, ClientInfo client, CancellationToken ct)
    {
        if (!secrets.TryReadUnsubscribeToken(token, out var userId) || !await db.Users.AnyAsync(u => u.Id == userId, ct))
        {
            return false;
        }
        if (await IsSubscribedAsync(userId, ct))
        {
            var now = time.GetUtcNow();
            db.Consents.Add(accounts.NewConsent(userId, granted: false, ConsentSource.UnsubscribeLink, client, now));
            await db.SaveChangesAsync(ct);
            await db.Outbox
                .Where(o => o.UserId == userId && o.Status == OutboxStatus.Pending
                            && (o.Kind == NotificationKind.NewSale || o.Kind == NotificationKind.EndingSoon))
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OutboxStatus.Skipped).SetProperty(o => o.LastError, "Unsubscribed."), ct);
        }
        return true; // idempotent: a second click is still a success
    }

    private async Task<bool> IsSubscribedAsync(Guid userId, CancellationToken ct) =>
        await db.Consents
            .Where(c => c.UserId == userId && c.Purpose == ConsentPurpose.EmailAlerts)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Select(c => (bool?)c.Granted)
            .FirstOrDefaultAsync(ct) == true;

    /// <summary>"kim@example.com" → "k•••m@example.com".</summary>
    internal static string Mask(string email)
    {
        var at = email.IndexOf('@');
        if (at <= 0)
        {
            return "•••";
        }
        var local = email[..at];
        var shown = local.Length <= 2 ? local[..1] + "•••" : $"{local[0]}•••{local[^1]}";
        return shown + email[at..];
    }
}
