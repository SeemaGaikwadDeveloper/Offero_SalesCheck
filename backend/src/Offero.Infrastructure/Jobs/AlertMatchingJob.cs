using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;
using Offero.Application.Notifications;
using Offero.Domain.Accounts;
using Offero.Domain.Sales;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Jobs;

/// <summary>
/// Finds users to tell about sales and queues one outbox item per (user, sale, kind):
/// "new sale" once a published sale becomes visible, "ending soon" before it ends.
/// Matching (favourites, location, filters, consent) runs in one SQL statement per batch;
/// the unique dedupe key makes re-runs harmless.
/// </summary>
public sealed class AlertMatchingJob(
    OfferoDbContext db,
    NpgsqlDataSource dataSource,
    IOptions<NotificationOptions> options,
    TimeProvider time,
    ILogger<AlertMatchingJob> logger)
{
    private const int BatchSize = 200;

    [AutomaticRetry(Attempts = 1)]
    [JobDisplayName("Match sale alerts")]
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var queued = 0;
        var checkedNew = 0;
        var checkedFresh = 0;

        // New sales: visible, not handled yet. Only "fresh" ones are announced (no flood after downtime).
        var freshSince = now.AddHours(-options.Value.NewSaleWindowHours);
        while (true)
        {
            var batch = await db.Sales.AsNoTracking()
                .Where(s => s.Status == SaleStatus.Published && s.AlertsProcessedAt == null
                            && s.StartsAt <= now && (s.EndsAt == null || s.EndsAt > now))
                .OrderBy(s => s.Id)
                .Select(s => new { s.Id, Fresh = (s.PublishedAt ?? s.StartsAt) >= freshSince || s.StartsAt >= freshSince })
                .Take(BatchSize)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0)
            {
                break;
            }
            var fresh = batch.Where(b => b.Fresh).Select(b => b.Id).ToArray();
            checkedNew += batch.Count;
            checkedFresh += fresh.Length;
            if (fresh.Length > 0)
            {
                queued += await QueueAsync(fresh, NotificationKind.NewSale, now, cancellationToken);
            }
            var ids = batch.Select(b => b.Id).ToList();
            await db.Sales.Where(s => ids.Contains(s.Id))
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.AlertsProcessedAt, now), cancellationToken);
            if (batch.Count < BatchSize)
            {
                break;
            }
        }

        // Ending soon: visible sales ending within the largest per-user window.
        var horizon = now.AddHours(options.Value.EndingSoonMaxHours);
        var ending = await db.Sales.AsNoTracking()
            .Where(s => s.Status == SaleStatus.Published && s.StartsAt <= now && s.EndsAt != null && s.EndsAt > now && s.EndsAt <= horizon)
            .OrderBy(s => s.EndsAt)
            .Select(s => s.Id)
            .Take(2000)
            .ToArrayAsync(cancellationToken);
        if (ending.Length > 0)
        {
            queued += await QueueAsync(ending, NotificationKind.EndingSoon, now, cancellationToken);
        }

        if (queued > 0 || checkedNew > 0)
        {
            // Logged also when nothing matched, so "why no e-mail?" can be answered from the log.
            logger.LogInformation(
                "Alert matching: {New} newly visible sales ({Fresh} recent enough to announce), {Ending} ending soon, {Queued} alerts queued",
                checkedNew, checkedFresh, ending.Length, queued);
        }
        return queued;
    }

    private async Task<int> QueueAsync(Guid[] saleIds, NotificationKind kind, DateTimeOffset now, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand(MatchSql);
        command.Parameters.Add(new NpgsqlParameter("ids", NpgsqlDbType.Array | NpgsqlDbType.Uuid) { Value = saleIds });
        command.Parameters.Add(new NpgsqlParameter("kind", NpgsqlDbType.Integer) { Value = (int)kind });
        command.Parameters.Add(new NpgsqlParameter("prefix", NpgsqlDbType.Text) { Value = kind == NotificationKind.NewSale ? "new:" : "ending:" });
        command.Parameters.Add(new NpgsqlParameter("now", NpgsqlDbType.TimestampTz) { Value = now.UtcDateTime });
        return await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>
    /// A user is told about a sale when all of these hold:
    /// e-mail confirmed, e-mails on, the latest e-mail-alert consent is a grant, the kind is wanted
    /// (ending soon: within the user's hours), discount/type/category filters pass (a sale without
    /// categories passes the category filter),
    /// a favourite matches (retailer, brand of the sale, or a followed store where it is valid), and
    /// the sale is reachable: online (if wanted), at a followed store, or at a store within the radius
    /// of the user's home postcode (no postcode: any store).
    /// Instant users get it now; digest users at their next digest hour (Berlin time).
    /// </summary>
    internal const string MatchSql = """
        INSERT INTO notification_outbox (id, user_id, channel, kind, sale_id, dedupe_key, payload, status, scheduled_for, attempts, created_at)
        SELECT gen_random_uuid(), p.user_id, 1, @kind, s.id,
               @prefix || p.user_id::text || ':' || s.id::text, '{}'::jsonb, 1,
               CASE WHEN p.frequency = 1 THEN @now ELSE
                   (SELECT CASE WHEN d > @now THEN d ELSE d + interval '1 day' END
                    FROM (SELECT (date_trunc('day', @now AT TIME ZONE 'Europe/Berlin') + make_interval(hours => p.digest_hour))
                                 AT TIME ZONE 'Europe/Berlin' AS d) AS next_digest)
               END,
               0, @now
        FROM sales s
        CROSS JOIN alert_preferences p
        JOIN users u ON u.id = p.user_id
        CROSS JOIN LATERAL (
            SELECT
                EXISTS (SELECT 1 FROM favourite_retailers f WHERE f.user_id = p.user_id AND f.retailer_id = s.retailer_id) AS fav_retailer,
                EXISTS (SELECT 1 FROM favourite_brands f JOIN sale_brands sb ON sb.brand_id = f.brand_id
                        WHERE f.user_id = p.user_id AND sb.sale_id = s.id) AS fav_brand,
                (s.channel IN (2, 3) AND EXISTS (
                    SELECT 1 FROM favourite_stores f JOIN stores st ON st.id = f.store_id
                    WHERE f.user_id = p.user_id AND st.status = 1
                      AND ((s.applies_to_all_stores AND st.retailer_id = s.retailer_id)
                           OR EXISTS (SELECT 1 FROM sale_stores ss WHERE ss.sale_id = s.id AND ss.store_id = st.id)))) AS fav_store,
                (s.channel IN (2, 3) AND (p.home_location IS NULL OR EXISTS (
                    SELECT 1 FROM stores st
                    WHERE st.status = 1
                      AND ((s.applies_to_all_stores AND st.retailer_id = s.retailer_id)
                           OR EXISTS (SELECT 1 FROM sale_stores ss WHERE ss.sale_id = s.id AND ss.store_id = st.id))
                      AND ST_DWithin(st.location, p.home_location, p.radius_km * 1000.0)))) AS store_near
        ) AS m
        WHERE s.id = ANY (@ids)
          AND u.email_confirmed
          AND p.email_enabled
          AND (SELECT c.granted FROM consents c
               WHERE c.user_id = p.user_id AND c.purpose = 1
               ORDER BY c.created_at DESC, c.id DESC LIMIT 1) IS TRUE
          AND CASE WHEN @kind = 1 THEN p.notify_new_sales
                   ELSE p.notify_ending_soon AND s.ends_at <= @now + make_interval(hours => p.ending_soon_hours) END
          AND (p.min_discount_pct IS NULL OR COALESCE(s.discount_max_pct, 0) >= p.min_discount_pct)
          AND (cardinality(p.sale_types) = 0 OR s.sale_type = ANY (p.sale_types))
          AND (cardinality(p.category_ids) = 0
               OR NOT EXISTS (SELECT 1 FROM sale_categories sc WHERE sc.sale_id = s.id)   -- uncategorised sales are not filtered out
               OR EXISTS (SELECT 1 FROM sale_categories sc WHERE sc.sale_id = s.id AND sc.category_id = ANY (p.category_ids)))
          AND (m.fav_retailer OR m.fav_brand OR m.fav_store)
          AND ((s.channel IN (1, 3) AND p.include_online) OR m.fav_store OR m.store_near)
        ON CONFLICT (dedupe_key) DO NOTHING
        """;
}
