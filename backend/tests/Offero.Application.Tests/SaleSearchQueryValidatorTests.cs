using Offero.Application.Sales;
using Offero.Domain.Sales;

namespace Offero.Application.Tests;

public class SaleSearchQueryValidatorTests
{
    private readonly SaleSearchQueryValidator _validator = new();

    [Fact]
    public void Empty_query_is_valid() => _validator.Validate(new SaleSearchQuery()).IsValid.ShouldBeTrue();

    [Fact]
    public void Full_valid_query_passes()
    {
        var query = new SaleSearchQuery
        {
            Lat = 52.52, Lng = 13.40, RadiusKm = 5, Q = "jacke", SaleTypes = ["seasonal", "midSeason", "mid-season"],
            Channel = "inStore", MinDiscount = 30, Sort = "distance", Page = 2, PageSize = 50,
        };

        _validator.Validate(query).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(52.5, null)]
    [InlineData(null, 13.4)]
    [InlineData(95.0, 13.4)]
    public void Lat_and_lng_must_be_valid_and_paired(double? lat, double? lng) =>
        _validator.Validate(new SaleSearchQuery { Lat = lat, Lng = lng }).IsValid.ShouldBeFalse();

    [Theory]
    [InlineData("1011")]
    [InlineData("abcde")]
    [InlineData("101155")]
    public void Postcode_must_have_five_digits(string postcode) =>
        _validator.Validate(new SaleSearchQuery { Postcode = postcode }).IsValid.ShouldBeFalse();

    [Fact]
    public void Unknown_enum_values_are_rejected_with_field_errors()
    {
        var result = _validator.Validate(new SaleSearchQuery { SaleTypes = ["blackFriday"], Channel = "drone", Sort = "random" });

        result.IsValid.ShouldBeFalse();
        result.Errors.Select(e => e.PropertyName.Split('[')[0]).Distinct()
            .ShouldBe(new[] { "SaleTypes", "Channel", "Sort" }, ignoreOrder: true);
    }

    [Theory]
    [InlineData(0.1)]
    [InlineData(80.0)]
    public void Radius_is_limited(double radius) =>
        _validator.Validate(new SaleSearchQuery { RadiusKm = radius }).IsValid.ShouldBeFalse();

    [Fact]
    public void Page_size_is_capped() =>
        _validator.Validate(new SaleSearchQuery { PageSize = 500 }).IsValid.ShouldBeFalse();

    [Fact]
    public void Numeric_enum_values_are_not_accepted() =>
        _validator.Validate(new SaleSearchQuery { SaleTypes = ["1"] }).IsValid.ShouldBeFalse();

    [Fact]
    public void Parsing_helpers_tolerate_case_and_separators()
    {
        var query = new SaleSearchQuery { SaleTypes = ["FLASH", "mid_season", "flash"], Channel = "both", Sort = "Discount" };

        query.ParsedSaleTypes().ShouldBe(new[] { SaleType.Flash, SaleType.MidSeason }, ignoreOrder: true);
        query.ParsedChannel().ShouldBeNull(); // "both" means no channel filter
        query.ParsedSort().ShouldBe(SaleSort.Discount);
    }
}
