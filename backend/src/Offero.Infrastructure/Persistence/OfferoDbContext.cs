using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Offero.Application.Security;
using Offero.Domain.Accounts;
using Offero.Domain.Catalogue;
using Offero.Domain.Common;
using Offero.Domain.Geography;
using Offero.Domain.Imports;
using Offero.Domain.Sales;
using Offero.Infrastructure.Identity;
using Offero.Infrastructure.Persistence.Audit;

namespace Offero.Infrastructure.Persistence;

/// <summary>
/// EF Core context for data access. The schema itself is owned by the SQL scripts in
/// Persistence/Migrations (applied by <see cref="Migrations.SqlMigrator"/>); this model maps onto it.
/// Every save also writes audit entries for catalogue changes, attributed to the current user.
/// </summary>
public sealed class OfferoDbContext(DbContextOptions<OfferoDbContext> options, TimeProvider time, ICurrentUser currentUser)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<City> Cities => Set<City>();
    public DbSet<Postcode> Postcodes => Set<Postcode>();
    public DbSet<Retailer> Retailers => Set<Retailer>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleTranslation> SaleTranslations => Set<SaleTranslation>();
    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();
    public DbSet<DataSource> DataSources => Set<DataSource>();
    public DbSet<ImportRun> ImportRuns => Set<ImportRun>();
    public DbSet<ImportItem> ImportItems => Set<ImportItem>();
    public DbSet<ImportError> ImportErrors => Set<ImportError>();
    public DbSet<DuplicateCandidate> DuplicateCandidates => Set<DuplicateCandidate>();
    public DbSet<FavouriteRetailer> FavouriteRetailers => Set<FavouriteRetailer>();
    public DbSet<FavouriteBrand> FavouriteBrands => Set<FavouriteBrand>();
    public DbSet<FavouriteStore> FavouriteStores => Set<FavouriteStore>();
    public DbSet<AlertPreferences> AlertPreferences => Set<AlertPreferences>();
    public DbSet<Consent> Consents => Set<Consent>();
    public DbSet<EmailOptInToken> EmailOptInTokens => Set<EmailOptInToken>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    /// <summary>Bulk jobs such as sample seeding switch auditing off.</summary>
    public bool SuppressAudit { get; set; }

    /// <summary>
    /// Who to name in the audit log when there is no signed-in user, e.g. "import:Nordlicht feed"
    /// or "job:expiry". Background jobs set this before saving.
    /// </summary>
    public string? SystemActor { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder); // Identity model

        modelBuilder.Entity<AppUser>().ToTable("users");
        modelBuilder.Entity<IdentityRole<Guid>>().ToTable("roles");
        modelBuilder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        modelBuilder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        modelBuilder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");
        modelBuilder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        modelBuilder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OfferoDbContext).Assembly);
        modelBuilder.UseSnakeCaseColumns();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        BeforeSave();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        BeforeSave();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void BeforeSave()
    {
        ChangeTracker.DetectChanges();
        var now = time.GetUtcNow();
        foreach (var entry in ChangeTracker.Entries<IHasTimestamps>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }

        if (!SuppressAudit)
        {
            AuditLog.AddRange(AuditCapture.Collect(ChangeTracker, currentUser, now, SystemActor));
        }
    }
}
