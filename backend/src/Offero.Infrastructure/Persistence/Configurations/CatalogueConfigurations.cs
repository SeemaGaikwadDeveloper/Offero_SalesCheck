using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Offero.Domain.Catalogue;

namespace Offero.Infrastructure.Persistence.Configurations;

internal sealed class RetailerConfiguration : IEntityTypeConfiguration<Retailer>
{
    public void Configure(EntityTypeBuilder<Retailer> b)
    {
        b.ToTable("retailers");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.Slug).IsUnique();
        b.HasMany(x => x.Stores).WithOne(x => x.Retailer).HasForeignKey(x => x.RetailerId);
        b.HasMany(x => x.Brands).WithMany()
            .UsingEntity<Dictionary<string, object>>(
                "retailer_brands",
                right => right.HasOne<Brand>().WithMany().HasForeignKey("brand_id"),
                left => left.HasOne<Retailer>().WithMany().HasForeignKey("retailer_id"),
                join =>
                {
                    join.ToTable("retailer_brands");
                    join.HasKey("retailer_id", "brand_id");
                });
    }
}

internal sealed class BrandConfiguration : IEntityTypeConfiguration<Brand>
{
    public void Configure(EntityTypeBuilder<Brand> b)
    {
        b.ToTable("brands");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.Slug).IsUnique();
    }
}

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.ToTable("categories");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.Slug).IsUnique();
    }
}

internal sealed class StoreConfiguration : IEntityTypeConfiguration<Store>
{
    public void Configure(EntityTypeBuilder<Store> b)
    {
        b.ToTable("stores");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Location).HasColumnType("geography (point, 4326)");
        b.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId);
    }
}
