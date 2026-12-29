using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Offero.Domain.Catalogue;
using Offero.Domain.Sales;

namespace Offero.Infrastructure.Persistence.Configurations;

internal sealed class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> b)
    {
        b.ToTable("sales");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasOne(x => x.Retailer).WithMany().HasForeignKey(x => x.RetailerId);
        b.HasMany(x => x.Translations).WithOne().HasForeignKey(x => x.SaleId);

        ManyToMany<Store>(b.HasMany(x => x.Stores).WithMany(), "sale_stores", "store_id");
        ManyToMany<Brand>(b.HasMany(x => x.Brands).WithMany(), "sale_brands", "brand_id");
        ManyToMany<Category>(b.HasMany(x => x.Categories).WithMany(), "sale_categories", "category_id");
    }

    private static void ManyToMany<TRight>(CollectionCollectionBuilder<TRight, Sale> builder, string table, string rightKey)
        where TRight : class =>
        builder.UsingEntity<Dictionary<string, object>>(
            table,
            right => right.HasOne<TRight>().WithMany().HasForeignKey(rightKey),
            left => left.HasOne<Sale>().WithMany().HasForeignKey("sale_id"),
            join =>
            {
                join.ToTable(table);
                join.HasKey("sale_id", rightKey);
            });
}

internal sealed class SaleTranslationConfiguration : IEntityTypeConfiguration<SaleTranslation>
{
    public void Configure(EntityTypeBuilder<SaleTranslation> b)
    {
        b.ToTable("sale_translations");
        b.HasKey(x => new { x.SaleId, x.Locale });
    }
}
