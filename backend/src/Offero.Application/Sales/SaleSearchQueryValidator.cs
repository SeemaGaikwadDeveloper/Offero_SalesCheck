using FluentValidation;
using Offero.Application.Common;
using Offero.Application.Geo;
using Offero.Domain.Sales;

namespace Offero.Application.Sales;

public sealed class SaleSearchQueryValidator : AbstractValidator<SaleSearchQuery>
{
    public SaleSearchQueryValidator()
    {
        this.AddLocationRules();

        RuleFor(x => x.Q).MaximumLength(100);
        RuleForEach(x => x.SaleTypes!)
            .Must(v => EnumParsing.TryParse<SaleType>(v, out _))
            .WithMessage("Unknown sale type '{PropertyValue}'. Use seasonal, midSeason, clearance, flash or other.");
        RuleFor(x => x.SaleTypes).Must(v => v!.Length <= 10).When(x => x.SaleTypes is not null);
        RuleFor(x => x.Channel)
            .Must(v => EnumParsing.TryParse<SaleChannel>(v, out _))
            .When(x => x.Channel is not null)
            .WithMessage("channel must be inStore, online or both.");
        RuleFor(x => x.Sort)
            .Must(v => EnumParsing.TryParse<SaleSort>(v, out _))
            .When(x => x.Sort is not null)
            .WithMessage("sort must be endingSoon, discount, newest or distance.");
        RuleFor(x => x.RetailerIds).Must(v => v!.Length <= 50).When(x => x.RetailerIds is not null);
        RuleFor(x => x.BrandIds).Must(v => v!.Length <= 50).When(x => x.BrandIds is not null);
        RuleFor(x => x.CategoryIds).Must(v => v!.Length <= 50).When(x => x.CategoryIds is not null);
        RuleFor(x => x.MinDiscount).InclusiveBetween(0, 100).When(x => x.MinDiscount.HasValue);
        RuleFor(x => x.Page).InclusiveBetween(1, 1000).When(x => x.Page.HasValue);
        RuleFor(x => x.PageSize).InclusiveBetween(1, SaleSearchQuery.MaxPageSize).When(x => x.PageSize.HasValue);
    }
}
