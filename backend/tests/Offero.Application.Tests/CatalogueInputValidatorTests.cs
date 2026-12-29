using Offero.Application.Admin;
using Offero.Domain.Catalogue;

namespace Offero.Application.Tests;

public class CatalogueInputValidatorTests
{
    [Theory]
    [InlineData("nordlicht-mode", true)]
    [InlineData("nordlicht--mode", false)]
    [InlineData("Nordlicht", false)]
    [InlineData("-mode", false)]
    [InlineData("mode 2", false)]
    public void Retailer_slugs(string slug, bool valid) =>
        new RetailerInputValidator()
            .Validate(new RetailerInput("Name", slug, null, null, null, true, RetailerStatus.Active, null))
            .IsValid.ShouldBe(valid);

    [Fact]
    public void Store_coordinates_must_be_paired_and_postcode_valid()
    {
        var validator = new StoreInputValidator();
        var valid = new StoreInput(Guid.NewGuid(), "Store", "Alexanderplatz", "9", "10178", null, 52.52, 13.41, null, StoreStatus.Active);

        validator.Validate(valid).IsValid.ShouldBeTrue();
        validator.Validate(valid with { Lat = null, Lng = null }).IsValid.ShouldBeTrue(); // geocoded server-side
        validator.Validate(valid with { Lng = null }).IsValid.ShouldBeFalse();
        validator.Validate(valid with { Postcode = "1017" }).IsValid.ShouldBeFalse();
        validator.Validate(valid with { Phone = "<script>" }).IsValid.ShouldBeFalse();
    }
}
