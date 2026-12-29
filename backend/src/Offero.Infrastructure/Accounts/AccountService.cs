using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Offero.Application.Accounts;
using Offero.Application.Common;
using Offero.Application.Geo;
using Offero.Application.Notifications;
using Offero.Domain.Accounts;
using Offero.Domain.Common;
using Offero.Domain.Sales;
using Offero.Infrastructure.Notifications;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Accounts;

internal sealed class AccountService(
    OfferoDbContext db,
    IPostcodeLookup postcodes,
    NotificationSecrets secrets,
    IOptions<NotificationOptions> options,
    TimeProvider time) : IAccountService
{
    private const int MaxFavouritesPerKind = 200;

    // ------------------------------------------------------------------ favourites

    public async Task<FavouritesDto> GetFavouritesAsync(Guid userId, CancellationToken ct)
    {
        var retailers = await db.FavouriteRetailers.Where(f => f.UserId == userId)
            .Join(db.Retailers, f => f.RetailerId, r => r.Id, (f, r) => r)
            .OrderBy(r => r.Name)
            .Select(r => new NamedRef(r.Id, r.Name, r.Slug))
            .ToListAsync(ct);
        var brands = await db.FavouriteBrands.Where(f => f.UserId == userId)
            .Join(db.Brands, f => f.BrandId, b => b.Id, (f, b) => b)
            .OrderBy(b => b.Name)
            .Select(b => new NamedRef(b.Id, b.Name, b.Slug))
            .ToListAsync(ct);
        var stores = await db.FavouriteStores.Where(f => f.UserId == userId)
            .Join(db.Stores, f => f.StoreId, s => s.Id, (f, s) => s)
            .OrderBy(s => s.Name)
            .Select(s => new FavouriteStoreDto(s.Id, s.Name, s.RetailerId, s.Retailer.Name, s.Street, s.HouseNumber, s.Postcode))
            .ToListAsync(ct);
        return new FavouritesDto(retailers, brands, stores);
    }

    public async Task AddFavouriteAsync(Guid userId, FavouriteKind kind, Guid id, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        switch (kind)
        {
            case FavouriteKind.Retailers:
                if (!await db.Retailers.AnyAsync(r => r.Id == id, ct)) throw new NotFoundException("Retailer", id);
                if (await db.FavouriteRetailers.AnyAsync(f => f.UserId == userId && f.RetailerId == id, ct)) return;
                await EnsureBelowLimitAsync(db.FavouriteRetailers.CountAsync(f => f.UserId == userId, ct));
                db.FavouriteRetailers.Add(new FavouriteRetailer { UserId = userId, RetailerId = id, CreatedAt = now });
                break;
            case FavouriteKind.Brands:
                if (!await db.Brands.AnyAsync(b => b.Id == id, ct)) throw new NotFoundException("Brand", id);
                if (await db.FavouriteBrands.AnyAsync(f => f.UserId == userId && f.BrandId == id, ct)) return;
                await EnsureBelowLimitAsync(db.FavouriteBrands.CountAsync(f => f.UserId == userId, ct));
                db.FavouriteBrands.Add(new FavouriteBrand { UserId = userId, BrandId = id, CreatedAt = now });
                break;
            case FavouriteKind.Stores:
                if (!await db.Stores.AnyAsync(s => s.Id == id, ct)) throw new NotFoundException("Store", id);
                if (await db.FavouriteStores.AnyAsync(f => f.UserId == userId && f.StoreId == id, ct)) return;
                await EnsureBelowLimitAsync(db.FavouriteStores.CountAsync(f => f.UserId == userId, ct));
                db.FavouriteStores.Add(new FavouriteStore { UserId = userId, StoreId = id, CreatedAt = now });
                break;
            default:
                throw new RequestValidationException("kind", "Unknown favourite type.");
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task RemoveFavouriteAsync(Guid userId, FavouriteKind kind, Guid id, CancellationToken ct)
    {
        _ = kind switch
        {
            FavouriteKind.Retailers => await db.FavouriteRetailers.Where(f => f.UserId == userId && f.RetailerId == id).ExecuteDeleteAsync(ct),
            FavouriteKind.Brands => await db.FavouriteBrands.Where(f => f.UserId == userId && f.BrandId == id).ExecuteDeleteAsync(ct),
            FavouriteKind.Stores => await db.FavouriteStores.Where(f => f.UserId == userId && f.StoreId == id).ExecuteDeleteAsync(ct),
            _ => throw new RequestValidationException("kind", "Unknown favourite type."),
        };
    }

    private static async Task EnsureBelowLimitAsync(Task<int> count)
    {
        if (await count >= MaxFavouritesPerKind)
        {
            throw new ConflictException($"You can follow at most {MaxFavouritesPerKind} of each.");
        }
    }

    // ------------------------------------------------------------------ alert preferences

    public async Task<AlertSettingsDto> GetAlertSettingsAsync(Guid userId, CancellationToken ct)
    {
        var prefs = await db.AlertPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct)
                    ?? new AlertPreferences { UserId = userId };
        var confirmed = await db.Users.Where(u => u.Id == userId).Select(u => (bool?)u.EmailConfirmed).FirstOrDefaultAsync(ct)
                        ?? throw new NotFoundException("User", userId);
        var (state, since) = await ConsentStateAsync(userId, ct);
        return new AlertSettingsDto(ToInput(prefs), confirmed, state, since,
            confirmed && state == AlertConsentState.Active && prefs.EmailEnabled);
    }

    public async Task<AlertSettingsDto> UpdateAlertPreferencesAsync(Guid userId, AlertPreferencesInput input, CancellationToken ct)
    {
        var prefs = await db.AlertPreferences.AsTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (prefs is null)
        {
            prefs = new AlertPreferences { UserId = userId };
            db.AlertPreferences.Add(prefs);
        }

        var postcode = string.IsNullOrWhiteSpace(input.HomePostcode) ? null : input.HomePostcode.Trim();
        if (postcode != prefs.HomePostcode || (postcode is not null && prefs.HomeLocation is null))
        {
            if (postcode is null)
            {
                prefs.HomeLocation = null;
            }
            else
            {
                var location = await postcodes.FindAsync(postcode, ct)
                               ?? throw new RequestValidationException("homePostcode", $"Postcode {postcode} could not be found.");
                prefs.HomeLocation = GeoPoints.Create(location.Lat, location.Lng);
            }
            prefs.HomePostcode = postcode;
        }

        var categoryIds = (input.CategoryIds ?? []).Distinct().ToList();
        if (categoryIds.Count > 0 && await db.Categories.CountAsync(c => categoryIds.Contains(c.Id), ct) != categoryIds.Count)
        {
            throw new RequestValidationException("categoryIds", "One or more categories do not exist.");
        }
        // Everything ticked means "no filter" (also for categories added later).
        if (categoryIds.Count > 0 && categoryIds.Count == await db.Categories.CountAsync(ct))
        {
            categoryIds = [];
        }
        var saleTypes = (input.SaleTypes ?? []).Distinct().Select(t => (int)t).Order().ToList();
        if (saleTypes.Count == Enum.GetValues<SaleType>().Length)
        {
            saleTypes = [];
        }

        prefs.EmailEnabled = input.EmailEnabled;
        prefs.NotifyNewSales = input.NotifyNewSales;
        prefs.NotifyEndingSoon = input.NotifyEndingSoon;
        prefs.EndingSoonHours = input.EndingSoonHours;
        prefs.Frequency = input.Frequency;
        prefs.DigestHour = input.DigestHour;
        prefs.MinDiscountPct = input.MinDiscountPct;
        prefs.RadiusKm = input.RadiusKm;
        prefs.IncludeOnline = input.IncludeOnline;
        prefs.CategoryIds = categoryIds;
        prefs.SaleTypes = saleTypes;
        prefs.MaxEmailsPerDay = input.MaxEmailsPerDay;
        await db.SaveChangesAsync(ct);

        if (!prefs.EmailEnabled)
        {
            await SkipPendingAlertsAsync(userId, "E-mail alerts switched off.", ct);
        }
        return await GetAlertSettingsAsync(userId, ct);
    }

    private static AlertPreferencesInput ToInput(AlertPreferences p) => new(
        p.EmailEnabled, p.NotifyNewSales, p.NotifyEndingSoon, p.EndingSoonHours, p.Frequency, p.DigestHour, p.MinDiscountPct,
        p.HomePostcode, p.RadiusKm, p.IncludeOnline, p.CategoryIds, p.SaleTypes.Select(t => (SaleType)t).ToList(), p.MaxEmailsPerDay);

    // ------------------------------------------------------------------ consent (double opt-in)

    public async Task<IReadOnlyList<ConsentDto>> GetConsentsAsync(Guid userId, CancellationToken ct) =>
        await db.Consents.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new ConsentDto(c.Purpose, c.Granted, c.Source, c.PolicyVersion, c.CreatedAt))
            .ToListAsync(ct);

    public async Task<AlertSettingsDto> SetAlertsConsentAsync(Guid userId, bool granted, ClientInfo client, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var (state, _) = await ConsentStateAsync(userId, ct);

        // Any open opt-in link is superseded by this decision.
        await db.EmailOptInTokens
            .Where(t => t.UserId == userId && t.ConfirmedAt == null && t.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ExpiresAt, now), ct);

        if (granted)
        {
            if (state == AlertConsentState.Active)
            {
                return await GetAlertSettingsAsync(userId, ct);
            }
            var confirmed = await db.Users.Where(u => u.Id == userId).Select(u => u.EmailConfirmed).FirstAsync(ct);
            if (!confirmed)
            {
                throw new ConflictException("Confirm your e-mail address first.");
            }

            var (token, hash) = NotificationSecrets.NewOneTimeToken();
            db.EmailOptInTokens.Add(new EmailOptInToken
            {
                UserId = userId,
                Purpose = ConsentPurpose.EmailAlerts,
                TokenHash = hash,
                ExpiresAt = now.AddHours(options.Value.OptInTokenHours),
                CreatedAt = now,
            });
            db.Outbox.Add(AccountMailer.AccountMail(userId, NotificationKind.AlertsOptIn,
                options.Value.WebUrl($"/alerts/confirm?token={token}"), now));
            await db.SaveChangesAsync(ct);
        }
        else if (state == AlertConsentState.Active)
        {
            db.Consents.Add(NewConsent(userId, granted: false, ConsentSource.Settings, client, now));
            await db.SaveChangesAsync(ct);
            await SkipPendingAlertsAsync(userId, "Consent withdrawn.", ct);
        }

        return await GetAlertSettingsAsync(userId, ct);
    }

    public async Task<bool> ConfirmOptInAsync(string token, ClientInfo client, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var hash = NotificationSecrets.HashOneTimeToken(token.Trim());
        var optIn = await db.EmailOptInTokens.AsTracking()
            .FirstOrDefaultAsync(t => t.TokenHash == hash && t.ConfirmedAt == null && t.ExpiresAt > now, ct);
        if (optIn is null)
        {
            return false;
        }

        optIn.ConfirmedAt = now;
        db.Consents.Add(NewConsent(optIn.UserId, granted: true, ConsentSource.DoubleOptIn, client, now));
        if (!await db.AlertPreferences.AnyAsync(p => p.UserId == optIn.UserId, ct))
        {
            db.AlertPreferences.Add(new AlertPreferences { UserId = optIn.UserId });
        }
        await db.SaveChangesAsync(ct);
        return true;
    }

    internal Consent NewConsent(Guid userId, bool granted, ConsentSource source, ClientInfo client, DateTimeOffset now) => new()
    {
        UserId = userId,
        SubjectId = userId,
        Purpose = ConsentPurpose.EmailAlerts,
        Granted = granted,
        PolicyVersion = options.Value.PolicyVersion,
        Source = source,
        IpHash = secrets.HashIp(client.IpAddress),
        UserAgent = client.UserAgent is { Length: > 300 } ua ? ua[..300] : client.UserAgent,
        CreatedAt = now,
    };

    private async Task<(AlertConsentState State, DateTimeOffset? Since)> ConsentStateAsync(Guid userId, CancellationToken ct)
    {
        var latest = await db.Consents.AsNoTracking()
            .Where(c => c.UserId == userId && c.Purpose == ConsentPurpose.EmailAlerts)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Select(c => new { c.Granted, c.CreatedAt })
            .FirstOrDefaultAsync(ct);
        if (latest is { Granted: true })
        {
            return (AlertConsentState.Active, latest.CreatedAt);
        }
        var now = time.GetUtcNow();
        var pending = await db.EmailOptInTokens.AnyAsync(t => t.UserId == userId && t.ConfirmedAt == null && t.ExpiresAt > now, ct);
        return (pending ? AlertConsentState.Pending : AlertConsentState.None, null);
    }

    private Task<int> SkipPendingAlertsAsync(Guid userId, string reason, CancellationToken ct) =>
        db.Outbox
            .Where(o => o.UserId == userId && o.Status == OutboxStatus.Pending
                        && (o.Kind == NotificationKind.NewSale || o.Kind == NotificationKind.EndingSoon))
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OutboxStatus.Skipped).SetProperty(o => o.LastError, reason), ct);

    // ------------------------------------------------------------------ GDPR

    public async Task<object> ExportAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw new NotFoundException("User", userId);
        var roles = await db.UserRoles.Where(r => r.UserId == userId)
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name)
            .ToListAsync(ct);
        var prefs = await db.AlertPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct);
        var notifications = await db.Outbox.AsNoTracking()
            .Where(o => o.UserId == userId)
            .OrderBy(o => o.CreatedAt)
            .Select(o => new { kind = o.Kind, status = o.Status, saleId = o.SaleId, o.ScheduledFor, o.SentAt, o.CreatedAt })
            .ToListAsync(ct);

        return new
        {
            exportedAt = time.GetUtcNow(),
            account = new
            {
                user.Id, user.Email, user.EmailConfirmed, user.DisplayName, user.PreferredLocale, user.CreatedAt, user.LastLoginAt,
                roles,
            },
            favourites = await GetFavouritesAsync(userId, ct),
            alertPreferences = prefs is null ? null : (object)new
            {
                preferences = ToInput(prefs),
                homeLocation = prefs.HomeLocation is { } p ? new { lat = p.Y, lng = p.X } : null,
            },
            consents = await GetConsentsAsync(userId, ct),
            notifications,
            note = "Consent records are kept, without a link to your account, after deletion as proof (GDPR Art. 7(1)).",
        };
    }

    public async Task DeleteAsync(Guid userId, ClientInfo client, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var (state, _) = await ConsentStateAsync(userId, ct);
        if (state == AlertConsentState.Active)
        {
            db.Consents.Add(NewConsent(userId, granted: false, ConsentSource.AccountDeletion, client, now));
            await db.SaveChangesAsync(ct);
        }

        // Keep the audit trail of staff actions, but without the e-mail address.
        await db.AuditLog.Where(a => a.ActorUserId == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.ActorEmail, (string?)null), ct);

        // Favourites, preferences, opt-in tokens, outbox rows and roles cascade in the database;
        // consents are de-linked (user_id → NULL) and keep their pseudonymous subject id.
        await db.Users.Where(u => u.Id == userId).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
