using Offero.Application.Accounts;
using Offero.Domain.Accounts;
using Offero.Domain.Sales;

namespace Offero.Application.Tests;

public class AccountValidatorTests
{
    private static AlertPreferencesInput Prefs() =>
        new(true, true, true, 24, AlertFrequency.Instant, 8, null, null, 10, true, [], [], 3);

    [Fact]
    public void Default_preferences_are_valid() =>
        new AlertPreferencesInputValidator().Validate(Prefs()).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData("radiusKm")]
    [InlineData("endingSoonHours")]
    [InlineData("digestHour")]
    [InlineData("minDiscountPct")]
    [InlineData("homePostcode")]
    [InlineData("maxEmailsPerDay")]
    public void Out_of_range_preferences_are_rejected(string field)
    {
        var input = field switch
        {
            "radiusKm" => Prefs() with { RadiusKm = 51 },
            "endingSoonHours" => Prefs() with { EndingSoonHours = 0 },
            "digestHour" => Prefs() with { DigestHour = 24 },
            "minDiscountPct" => Prefs() with { MinDiscountPct = 95 },
            "homePostcode" => Prefs() with { HomePostcode = "1017" },
            _ => Prefs() with { MaxEmailsPerDay = 50 },
        };
        var result = new AlertPreferencesInputValidator().Validate(input);
        result.Errors.ShouldContain(e => string.Equals(e.PropertyName, field, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Unknown_sale_type_is_rejected() =>
        new AlertPreferencesInputValidator().Validate(Prefs() with { SaleTypes = [(SaleType)42] }).IsValid.ShouldBeFalse();

    [Theory]
    [InlineData("not-an-email", "de")]
    [InlineData("kim@example.com", "fr")]
    public void Registration_needs_an_email_and_a_supported_language(string email, string locale) =>
        new RegisterRequestValidator().Validate(new RegisterRequest(email, "Sehr-Sicher-2026", null, locale)).IsValid.ShouldBeFalse();

    [Fact]
    public void Valid_registration_passes() =>
        new RegisterRequestValidator().Validate(new RegisterRequest("kim@example.com", "Sehr-Sicher-2026", "Kim", "en")).IsValid.ShouldBeTrue();
}
