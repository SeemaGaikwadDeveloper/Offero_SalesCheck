using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Offero.Domain.Geography;

namespace Offero.Infrastructure.Persistence.Configurations;

internal sealed class CityConfiguration : IEntityTypeConfiguration<City>
{
    public void Configure(EntityTypeBuilder<City> b)
    {
        b.ToTable("cities");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Centroid).HasColumnType("geography (point, 4326)");
        b.HasIndex(x => x.Slug).IsUnique();
    }
}

internal sealed class PostcodeConfiguration : IEntityTypeConfiguration<Postcode>
{
    public void Configure(EntityTypeBuilder<Postcode> b)
    {
        b.ToTable("postcodes");
        b.HasKey(x => x.Code);
        b.Property(x => x.Centroid).HasColumnType("geography (point, 4326)");
    }
}
