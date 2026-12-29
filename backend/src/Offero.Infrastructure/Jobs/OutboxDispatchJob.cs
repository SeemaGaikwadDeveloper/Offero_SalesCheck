using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;
using Offero.Application;
using Offero.Application.Accounts;
using Offero.Application.Notifications;
using Offero.Domain.Accounts;
using Offero.Domain.Sales;
using Offero.Infrastructure.Notifications;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Jobs;

/// <summary>
/// Sends due outbox rows. Account mails go out one by one; alert items due for the same user are
/// combined into one e-mail. Gates are checked again at send time (consent may have been withdrawn),
/// the daily cap moves surplus items to the next day, and failures retry with backoff.
/// Rows are claimed with FOR UPDATE SKIP LOCKED, so parallel runs never send twice.
/// </summary>
public sealed class OutboxDispatchJob(
    OfferoDbContext db,
    NpgsqlDataSource dataSource,
    IEmailSender sender,
    IUnsubscribeService unsubscribe,
    IOptions<NotificationOptions> notifications,
    IOptions<OfferoOptions> offero,
    TimeProvider time,
    ILogger<OutboxDispatchJob> logger)
{
    private const int BatchSize = 300;
    public const int MaxAttempts = 5;
    private static readonly TimeSpan StuckAfter = TimeSpan.FromMinutes(15);
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    [AutomaticRetry(Attempts = 0)]
    [JobDisplayName("Send e-mails")]
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var ids = await ClaimAsync(now, cancellationToken);
        if (ids.Count == 0)
        {
            return 0;
        }

        // The claim ran as raw SQL: drop any tracked copies so EF sees the rows as they are now ("sending").
        db.ChangeTracker.Clear();
        var rows = await db.Outbox.AsTracking().Where(o => ids.Contains(o.Id)).ToListAsync(cancellationToken);
        var userIds = rows.Select(r => r.UserId).Distinct().ToList();
        var users = await db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Email, u.DisplayName, u.PreferredLocale, u.EmailConfirmed })
            .ToDictionaryAsync(u => u.Id, cancellationToken);

        var sent = 0;
        foreach (var row in rows.Where(r => !r.IsAlertItem))
        {
            if (!users.TryGetValue(row.UserId, out var user) || user.Email is null)
            {
                Skip([row], "No e-mail address.");
                continue;
            }
            var link = JsonDocument.Parse(row.Payload).RootElement.TryGetProperty("link", out var l) ? l.GetString() : null;
            if (link is null)
            {
                Skip([row], "No link in payload.");
                continue;
            }
            var brand = offero.Value.BrandName;
            var content = row.Kind switch
            {
                NotificationKind.ConfirmEmail => EmailComposer.ConfirmEmail(user.PreferredLocale, brand, link),
                NotificationKind.ResetPassword => EmailComposer.ResetPassword(user.PreferredLocale, brand, link),
                _ => EmailComposer.AlertsOptIn(user.PreferredLocale, brand, link),
            };
            if (await TrySendAsync([row], user.Email, user.DisplayName, content, new Dictionary<string, string>(), now, cancellationToken))
            {
                row.Payload = "{}"; // the link holds a token: do not keep it
                sent++;
            }
        }

        foreach (var group in rows.Where(r => r.IsAlertItem).GroupBy(r => r.UserId))
        {
            sent += await SendAlertsAsync(group.ToList(), users.GetValueOrDefault(group.Key) is { } u
                ? (u.Email, u.DisplayName, u.PreferredLocale, u.EmailConfirmed)
                : (null, null, "de", false), now, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
        if (sent > 0)
        {
            logger.LogInformation("Sent {Count} e-mails", sent);
        }
        return sent;
    }

    private async Task<int> SendAlertsAsync(
        List<OutboxMessage> items, (string? Email, string? Name, string Locale, bool Confirmed) user, DateTimeOffset now, CancellationToken ct)
    {
        var userId = items[0].UserId;
        var prefs = await db.AlertPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct);
        var consent = await db.Consents.AsNoTracking()
            .Where(c => c.UserId == userId && c.Purpose == ConsentPurpose.EmailAlerts)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Select(c => (bool?)c.Granted).FirstOrDefaultAsync(ct);
        if (user.Email is null || !user.Confirmed || prefs is not { EmailEnabled: true } || consent != true)
        {
            Skip(items, "Alerts not allowed any more (consent, confirmation or settings).");
            return 0;
        }

        // Daily cap (Berlin day): surplus waits for tomorrow's digest hour.
        var dayStart = StartOfBerlinDay(now);
        var sentToday = await db.Outbox.AsNoTracking()
            .Where(o => o.UserId == userId && o.Status == OutboxStatus.Sent && o.SentAt >= dayStart && o.MessageId != null
                        && (o.Kind == NotificationKind.NewSale || o.Kind == NotificationKind.EndingSoon))
            .Select(o => o.MessageId).Distinct().CountAsync(ct);
        if (sentToday >= prefs.MaxEmailsPerDay)
        {
            var tomorrow = AtBerlinTime(TimeZoneInfo.ConvertTime(now, Berlin).Date.AddDays(1), prefs.DigestHour);
            foreach (var item in items)
            {
                item.Status = OutboxStatus.Pending;
                item.ScheduledFor = tomorrow;
            }
            return 0;
        }

        // Only sales that are still visible; one entry per sale (a "new" and an "ending soon" item may coincide).
        var saleIds = items.Select(i => i.SaleId!.Value).Distinct().ToList();
        var locale = user.Locale;
        var sales = await db.Sales.AsNoTracking()
            .Where(s => saleIds.Contains(s.Id) && s.Status == SaleStatus.Published && s.StartsAt <= now && (s.EndsAt == null || s.EndsAt > now))
            .Select(s => new
            {
                s.Id,
                Title = s.Translations.Where(t => t.Locale == locale).OrderBy(t => t.Locale).Select(t => t.Title).FirstOrDefault() ?? s.Title,
                RetailerName = s.Retailer.Name,
                s.DiscountMinPct, s.DiscountMaxPct, s.DiscountText, s.EndsAt, s.IsSample, s.PublishedAt,
            })
            .ToListAsync(ct);
        var visible = sales.Select(s => s.Id).ToHashSet();
        var gone = items.Where(i => !visible.Contains(i.SaleId!.Value)).ToList();
        Skip(gone, "Sale no longer visible.");
        var live = items.Except(gone).ToList();
        if (live.Count == 0)
        {
            return 0;
        }

        var endingOnly = live.GroupBy(i => i.SaleId!.Value)
            .ToDictionary(g => g.Key, g => g.All(i => i.Kind == NotificationKind.EndingSoon));
        var views = sales
            .Where(s => endingOnly.ContainsKey(s.Id))
            .OrderBy(s => endingOnly[s.Id]).ThenByDescending(s => s.DiscountMaxPct ?? 0).ThenBy(s => s.Title, StringComparer.Ordinal)
            .Select(s => new AlertSaleView(s.Id, s.Title, s.RetailerName, s.DiscountMinPct, s.DiscountMaxPct, s.DiscountText, s.EndsAt,
                endingOnly[s.Id], s.IsSample, notifications.Value.WebUrl($"/sales/{s.Id}")))
            .ToList();

        var token = unsubscribe.CreateToken(userId);
        var unsubscribePage = notifications.Value.WebUrl($"/unsubscribe?token={token}");
        var oneClick = notifications.Value.WebUrl($"/api/v1/notifications/unsubscribe?token={token}");
        var content = EmailComposer.Alerts(locale, offero.Value.BrandName, views, notifications.Value.WebUrl("/account#alerts"), unsubscribePage);
        var headers = new Dictionary<string, string>
        {
            // RFC 2369 / RFC 8058: mail clients show an "Unsubscribe" button that POSTs to this address.
            ["List-Unsubscribe"] = $"<{oneClick}>",
            ["List-Unsubscribe-Post"] = "List-Unsubscribe=One-Click",
        };
        return await TrySendAsync(live, user.Email, user.Name, content, headers, now, ct) ? 1 : 0;
    }

    private async Task<bool> TrySendAsync(
        List<OutboxMessage> rows, string to, string? name, EmailContent content, IReadOnlyDictionary<string, string> headers,
        DateTimeOffset now, CancellationToken ct)
    {
        try
        {
            await sender.SendAsync(new EmailMessage(to, name, content.Subject, content.Html, content.Text, headers), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Sending e-mail for {Count} outbox rows failed", rows.Count);
            foreach (var row in rows)
            {
                row.Attempts++;
                row.LastError = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
                row.Status = row.Attempts >= MaxAttempts ? OutboxStatus.Failed : OutboxStatus.Pending;
                row.ScheduledFor = now.AddMinutes(Math.Pow(2, row.Attempts)); // 2, 4, 8, 16 minutes
            }
            return false;
        }

        var messageId = Guid.CreateVersion7();
        foreach (var row in rows)
        {
            row.Attempts++;
            row.Status = OutboxStatus.Sent;
            row.SentAt = now;
            row.MessageId = messageId;
            row.LastError = null;
        }
        return true;
    }

    private static void Skip(IEnumerable<OutboxMessage> rows, string reason)
    {
        foreach (var row in rows)
        {
            row.Status = OutboxStatus.Skipped;
            row.LastError = reason;
        }
    }

    /// <summary>Marks due rows as "sending" (and frees rows stuck in "sending" after a crash).</summary>
    private async Task<List<Guid>> ClaimAsync(DateTimeOffset now, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand("""
            UPDATE notification_outbox SET status = 1
            WHERE status = 2 AND scheduled_for < @stuck;

            WITH due AS (
                SELECT id FROM notification_outbox
                WHERE status = 1 AND scheduled_for <= @now
                ORDER BY scheduled_for
                LIMIT @limit
                FOR UPDATE SKIP LOCKED)
            UPDATE notification_outbox o SET status = 2, scheduled_for = @now
            FROM due WHERE o.id = due.id
            RETURNING o.id;
            """);
        command.Parameters.Add(new NpgsqlParameter("now", NpgsqlDbType.TimestampTz) { Value = now.UtcDateTime });
        command.Parameters.Add(new NpgsqlParameter("stuck", NpgsqlDbType.TimestampTz) { Value = (now - StuckAfter).UtcDateTime });
        command.Parameters.Add(new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = BatchSize });
        var ids = new List<Guid>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        do
        {
            while (await reader.ReadAsync(ct))
            {
                ids.Add(reader.GetGuid(0));
            }
        } while (await reader.NextResultAsync(ct));
        return ids;
    }

    internal static DateTimeOffset StartOfBerlinDay(DateTimeOffset instant) =>
        AtBerlinTime(TimeZoneInfo.ConvertTime(instant, Berlin).Date, 0);

    /// <summary>The instant of <paramref name="hour"/>:00 Berlin time on the given Berlin calendar date.</summary>
    internal static DateTimeOffset AtBerlinTime(DateTime berlinDate, int hour)
    {
        var local = DateTime.SpecifyKind(berlinDate.Date.AddHours(hour), DateTimeKind.Unspecified);
        return new DateTimeOffset(local, Berlin.GetUtcOffset(local)).ToUniversalTime();
    }
}
