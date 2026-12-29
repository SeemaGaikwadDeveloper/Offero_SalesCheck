using FluentValidation;
using Offero.Application.Common;
using Offero.Domain.Common;
using Offero.Domain.Sales;

namespace Offero.Application.Admin;

internal static class Rules
{
    public const string SlugPattern = "^[a-z0-9]+(-[a-z0-9]+)*$";

    public static bool IsHttpUrl(string? value) =>
        value is null
        || (Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp));
}

public sealed class RetailerInputValidator : AbstractValidator<RetailerInput>
{
    public RetailerInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(80).Matches(Rules.SlugPattern)
            .WithMessage("Slug may contain lower-case letters, digits and single hyphens.");
        RuleFor(x => x.WebsiteUrl).MaximumLength(500).Must(Rules.IsHttpUrl).WithMessage("Must be an http(s) URL.");
        RuleFor(x => x.LogoUrl).MaximumLength(500).Must(Rules.IsHttpUrl).WithMessage("Must be an http(s) URL.");
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.BrandIds).Must(ids => ids!.Length <= 100).When(x => x.BrandIds is not null);
    }
}

public sealed class BrandInputValidator : AbstractValidator<BrandInput>
{
    public BrandInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(80).Matches(Rules.SlugPattern)
            .WithMessage("Slug may contain lower-case letters, digits and single hyphens.");
        RuleFor(x => x.WebsiteUrl).MaximumLength(500).Must(Rules.IsHttpUrl).WithMessage("Must be an http(s) URL.");
    }
}

public sealed class StoreInputValidator : AbstractValidator<StoreInput>
{
    public StoreInputValidator()
    {
        RuleFor(x => x.RetailerId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Street).NotEmpty().MaximumLength(160);
        RuleFor(x => x.HouseNumber).MaximumLength(20);
        RuleFor(x => x.Postcode).NotEmpty().Matches("^[0-9]{5}$").WithMessage("Postcode must have 5 digits.");
        RuleFor(x => x.CitySlug).Matches("^[a-z0-9-]{2,64}$").When(x => x.CitySlug is not null);
        RuleFor(x => x.Lat).InclusiveBetween(-90.0, 90.0).When(x => x.Lat.HasValue);
        RuleFor(x => x.Lng).InclusiveBetween(-180.0, 180.0).When(x => x.Lng.HasValue);
        RuleFor(x => x.Lat).NotNull().When(x => x.Lng.HasValue).WithMessage("lat and lng must be given together.");
        RuleFor(x => x.Lng).NotNull().When(x => x.Lat.HasValue).WithMessage("lat and lng must be given together.");
        RuleFor(x => x.Phone).MaximumLength(40).Matches(@"^[+0-9 ()/\-]{3,40}$").When(x => !string.IsNullOrEmpty(x.Phone));
        RuleFor(x => x.Status).IsInEnum();
    }
}

public sealed class SaleInputValidator : AbstractValidator<SaleInput>
{
    public SaleInputValidator()
    {
        RuleFor(x => x.RetailerId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().Length(3, 200);
        RuleFor(x => x.Description).MaximumLength(4000);
        RuleFor(x => x.Language).Must(Locales.IsSupported).WithMessage("language must be de or en.");
        RuleForEach(x => x.Translations!).ChildRules(t =>
        {
            t.RuleFor(x => x.Locale).Must(Locales.IsSupported).WithMessage("locale must be de or en.");
            t.RuleFor(x => x.Title).NotEmpty().Length(3, 200);
            t.RuleFor(x => x.Description).MaximumLength(4000);
        });
        RuleFor(x => x.Translations)
            .Must((input, translations) => translations!.All(t => !string.Equals(t.Locale, input.Language, StringComparison.OrdinalIgnoreCase))
                                           && translations!.Select(t => t.Locale.ToLowerInvariant()).Distinct().Count() == translations!.Length)
            .When(x => x.Translations is not null)
            .WithMessage("Translations need distinct locales different from the sale's language.");
        RuleFor(x => x.SaleType).IsInEnum();
        RuleFor(x => x.Channel).IsInEnum();
        RuleFor(x => x.DiscountMinPct).InclusiveBetween(0, 100).When(x => x.DiscountMinPct.HasValue);
        RuleFor(x => x.DiscountMaxPct).InclusiveBetween(0, 100).When(x => x.DiscountMaxPct.HasValue);
        RuleFor(x => x.DiscountMinPct)
            .LessThanOrEqualTo(x => x.DiscountMaxPct!.Value)
            .When(x => x.DiscountMinPct.HasValue && x.DiscountMaxPct.HasValue)
            .WithMessage("Minimum discount cannot exceed the maximum discount.");
        RuleFor(x => x.DiscountText).MaximumLength(100);
        RuleFor(x => x.StartsAt).NotEmpty();
        RuleFor(x => x.EndsAt)
            .GreaterThan(x => x.StartsAt).When(x => x.EndsAt.HasValue)
            .WithMessage("The end must be after the start.");
        RuleFor(x => x.EndsAt)
            .Must((input, end) => end!.Value <= input.StartsAt.AddDays(366)).When(x => x.EndsAt.HasValue)
            .WithMessage("A sale may run for at most one year.");
        RuleFor(x => x.SourceUrl).NotEmpty().MaximumLength(1000).Must(Rules.IsHttpUrl)
            .WithMessage("Every sale needs the http(s) link to its source.");
        RuleFor(x => x.StoreIds)
            .Must(ids => ids is { Length: > 0 })
            .When(x => !x.AppliesToAllStores && x.Channel != SaleChannel.Online)
            .WithMessage("Choose at least one store, or mark the sale as valid in all stores.");
        RuleFor(x => x.StoreIds).Must(ids => ids!.Length <= 200).When(x => x.StoreIds is not null);
        RuleFor(x => x.BrandIds).Must(ids => ids!.Length <= 50).When(x => x.BrandIds is not null);
        RuleFor(x => x.CategoryIds).Must(ids => ids!.Length <= 20).When(x => x.CategoryIds is not null);
    }
}

public sealed class RejectInputValidator : AbstractValidator<RejectInput>
{
    public RejectInputValidator() => RuleFor(x => x.Note).NotEmpty().Length(3, 1000);
}

public sealed class AddressInputValidator : AbstractValidator<AddressInput>
{
    public AddressInputValidator()
    {
        RuleFor(x => x.Street).NotEmpty().MaximumLength(160);
        RuleFor(x => x.HouseNumber).MaximumLength(20);
        RuleFor(x => x.Postcode).NotEmpty().Matches("^[0-9]{5}$");
        RuleFor(x => x.City).MaximumLength(80);
    }
}

public sealed class AdminSaleQueryValidator : AbstractValidator<AdminSaleQuery>
{
    public AdminSaleQueryValidator()
    {
        RuleFor(x => x.Status).Must(s => EnumParsing.TryParse<SaleStatus>(s, out _)).When(x => x.Status is not null)
            .WithMessage("Unknown status.");
        RuleFor(x => x.Q).MaximumLength(100);
        RuleFor(x => x.Page).InclusiveBetween(1, 10_000).When(x => x.Page.HasValue);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100).When(x => x.PageSize.HasValue);
    }
}
