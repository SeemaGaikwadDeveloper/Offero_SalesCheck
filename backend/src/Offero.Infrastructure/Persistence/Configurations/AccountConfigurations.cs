using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Offero.Domain.Accounts;
using Offero.Domain.Catalogue;
using Offero.Domain.Sales;
using Offero.Infrastructure.Identity;

namespace Offero.Infrastructure.Persistence.Configurations;

internal sealed class FavouriteRetailerConfiguration : IEntityTypeConfiguration<FavouriteRetailer>
{
    public void Configure(EntityTypeBuilder<FavouriteRetailer> b)
    {
        b.ToTable("favourite_retailers");
        b.HasKey(x => new { x.UserId, x.RetailerId });
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Retailer>().WithMany().HasForeignKey(x => x.RetailerId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class FavouriteBrandConfiguration : IEntityTypeConfiguration<FavouriteBrand>
{
    public void Configure(EntityTypeBuilder<FavouriteBrand> b)
    {
        b.ToTable("favourite_brands");
        b.HasKey(x => new { x.UserId, x.BrandId });
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Brand>().WithMany().HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class FavouriteStoreConfiguration : IEntityTypeConfiguration<FavouriteStore>
{
    public void Configure(EntityTypeBuilder<FavouriteStore> b)
    {
        b.ToTable("favourite_stores");
        b.HasKey(x => new { x.UserId, x.StoreId });
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Store>().WithMany().HasForeignKey(x => x.StoreId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AlertPreferencesConfiguration : IEntityTypeConfiguration<AlertPreferences>
{
    public void Configure(EntityTypeBuilder<AlertPreferences> b)
    {
        b.ToTable("alert_preferences");
        b.HasKey(x => x.UserId);
        b.HasOne<AppUser>().WithOne().HasForeignKey<AlertPreferences>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.HomeLocation).HasColumnType("geography (point, 4326)");
        b.PrimitiveCollection(x => x.CategoryIds); // uuid[]
        b.PrimitiveCollection(x => x.SaleTypes);   // integer[]
    }
}

internal sealed class ConsentConfiguration : IEntityTypeConfiguration<Consent>
{
    public void Configure(EntityTypeBuilder<Consent> b)
    {
        b.ToTable("consents");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class EmailOptInTokenConfiguration : IEntityTypeConfiguration<EmailOptInToken>
{
    public void Configure(EntityTypeBuilder<EmailOptInToken> b)
    {
        b.ToTable("email_optin_tokens");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> b)
    {
        b.ToTable("notification_outbox");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Payload).HasColumnType("jsonb");
        b.Ignore(x => x.IsAlertItem);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Sale>().WithMany().HasForeignKey(x => x.SaleId).OnDelete(DeleteBehavior.Cascade);
    }
}
