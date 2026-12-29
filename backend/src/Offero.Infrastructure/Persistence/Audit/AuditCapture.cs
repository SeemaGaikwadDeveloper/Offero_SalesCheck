using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using NetTopologySuite.Geometries;
using Offero.Application.Security;
using Offero.Infrastructure.Identity;

namespace Offero.Infrastructure.Persistence.Audit;

/// <summary>Turns pending EF changes into audit entries, saved in the same transaction.</summary>
internal static class AuditCapture
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Changes to these alone are not worth an audit entry (imports touch them on every run).</summary>
    private static readonly HashSet<string> Bookkeeping = ["UpdatedAt", "CreatedAt", "LastCheckedAt", "LastRunAt", "LastSuccessAt", "AlertsProcessedAt"];

    public static List<AuditEntry> Collect(ChangeTracker tracker, ICurrentUser? user, DateTimeOffset now, string? systemActor = null)
    {
        var entries = new List<AuditEntry>();
        foreach (var entry in tracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted) || IsExcluded(entry.Entity))
            {
                continue;
            }

            var changes = entry.State switch
            {
                EntityState.Added => entry.Properties.ToDictionary(p => p.Metadata.Name, p => Value(p.CurrentValue)),
                EntityState.Deleted => entry.Properties.ToDictionary(p => p.Metadata.Name, p => Value(p.OriginalValue)),
                _ => entry.Properties
                    .Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue) && !Bookkeeping.Contains(p.Metadata.Name))
                    .ToDictionary(p => p.Metadata.Name, p => (object?)new { old = Value(p.OriginalValue), @new = Value(p.CurrentValue) }),
            };
            if (entry.State == EntityState.Modified && changes.Count == 0)
            {
                continue;
            }

            entries.Add(new AuditEntry
            {
                At = now,
                ActorUserId = user?.UserId,
                ActorEmail = user?.Email ?? (user?.UserId is null ? systemActor : null),
                Action = entry.State switch
                {
                    EntityState.Added => "create",
                    EntityState.Deleted => "delete",
                    _ => "update",
                },
                EntityType = entry.Metadata.GetTableName() ?? entry.Metadata.ShortName(),
                EntityId = string.Join(",", entry.Metadata.FindPrimaryKey()!.Properties
                    .Select(k => Convert.ToString(entry.Property(k.Name).CurrentValue ?? entry.Property(k.Name).OriginalValue, CultureInfo.InvariantCulture))),
                Changes = JsonSerializer.Serialize(changes, Json),
            });
        }
        return entries;
    }

    private static bool IsExcluded(object entity) => entity switch
    {
        AuditEntry => true,
        AppUser => true, // login stamps, failed counts – not catalogue changes
        IdentityUserClaim<Guid> or IdentityUserLogin<Guid> or IdentityUserToken<Guid> or IdentityRoleClaim<Guid> => true,
        Domain.Geography.Postcode => true, // geocoder cache
        Domain.Imports.ImportRun or Domain.Imports.ImportItem or Domain.Imports.ImportError => true, // own log tables
        // Consumer account data is personal data, not catalogue editing: consents are their own proof,
        // the rest must disappear completely when an account is deleted.
        Domain.Accounts.FavouriteRetailer or Domain.Accounts.FavouriteBrand or Domain.Accounts.FavouriteStore => true,
        Domain.Accounts.AlertPreferences or Domain.Accounts.Consent or Domain.Accounts.EmailOptInToken or Domain.Accounts.OutboxMessage => true,
        _ => false,
    };

    private static object? Value(object? value) => value switch
    {
        Point p => string.Create(CultureInfo.InvariantCulture, $"{p.Y:F6},{p.X:F6}"),
        Enum e => e.ToString(),
        _ => value,
    };
}
