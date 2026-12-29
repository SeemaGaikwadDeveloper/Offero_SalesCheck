using Offero.Application.Admin;
using Offero.Domain.Sales;

namespace Offero.Application.Tests;

public class SaleInputValidatorTests
{
    private readonly SaleInputValidator _validator = new();
    private static readonly DateTimeOffset Start = new(2026, 12, 27, 9, 0, 0, TimeSpan.Zero);

    private static SaleInput Valid() => new(
        RetailerId: Guid.NewGuid(), Title: "Winterschlussverkauf", Description: null, Language: "de",
        Translations: [new SaleTranslationInput("en", "Winter sale", null)],
        SaleType: SaleType.Seasonal, Channel: SaleChannel.InStore,
        DiscountMinPct: 20, DiscountMaxPct: 50, DiscountText: null,
        StartsAt: Start, EndsAt: Start.AddDays(14), AppliesToAllStores: true,
        StoreIds: null, BrandIds: null, CategoryIds: null, SourceUrl: "https://example.com/sale");

    [Fact]
    public void Valid_sale_passes() => _validator.Validate(Valid()).IsValid.ShouldBeTrue();

    [Fact]
    public void Source_url_is_mandatory_and_must_be_http()
    {
        _validator.Validate(Valid() with { SourceUrl = "" }).IsValid.ShouldBeFalse();
        _validator.Validate(Valid() with { SourceUrl = "javascript:alert(1)" }).IsValid.ShouldBeFalse();
        _validator.Validate(Valid() with { SourceUrl = "ftp://example.com" }).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Discount_range_must_be_ordered() =>
        _validator.Validate(Valid() with { DiscountMinPct = 60, DiscountMaxPct = 50 }).IsValid.ShouldBeFalse();

    [Fact]
    public void End_must_be_after_start_and_within_a_year()
    {
        _validator.Validate(Valid() with { EndsAt = Start }).IsValid.ShouldBeFalse();
        _validator.Validate(Valid() with { EndsAt = Start.AddDays(400) }).IsValid.ShouldBeFalse();
        _validator.Validate(Valid() with { EndsAt = null }).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Store_specific_in_store_sale_needs_stores()
    {
        _validator.Validate(Valid() with { AppliesToAllStores = false, StoreIds = [] }).IsValid.ShouldBeFalse();
        _validator.Validate(Valid() with { AppliesToAllStores = false, StoreIds = [Guid.NewGuid()] }).IsValid.ShouldBeTrue();
        _validator.Validate(Valid() with { AppliesToAllStores = false, Channel = SaleChannel.Online }).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Translations_must_use_another_distinct_locale()
    {
        _validator.Validate(Valid() with { Translations = [new SaleTranslationInput("de", "Doppelt", null)] }).IsValid.ShouldBeFalse();
        _validator.Validate(Valid() with
        {
            Translations = [new SaleTranslationInput("en", "One", null), new SaleTranslationInput("EN", "Two", null)],
        }).IsValid.ShouldBeFalse();
        _validator.Validate(Valid() with { Translations = [new SaleTranslationInput("fr", "Soldes", null)] }).IsValid.ShouldBeFalse();
    }
}
