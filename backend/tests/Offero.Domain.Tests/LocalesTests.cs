using Offero.Domain.Common;

namespace Offero.Domain.Tests;

public class LocalesTests
{
    [Theory]
    [InlineData("de", true)]
    [InlineData("EN", true)]
    [InlineData("fr", false)]
    [InlineData(null, false)]
    public void IsSupported_accepts_only_german_and_english(string? locale, bool expected) =>
        Locales.IsSupported(locale).ShouldBe(expected);

    [Fact]
    public void Default_locale_is_german() => Locales.Default.ShouldBe("de");
}
