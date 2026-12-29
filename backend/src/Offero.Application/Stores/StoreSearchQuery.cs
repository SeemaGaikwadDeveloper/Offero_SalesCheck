using FluentValidation;
using Offero.Application.Geo;

namespace Offero.Application.Stores;

/// <summary>Query-string parameters of GET /api/v1/stores.</summary>
public sealed class StoreSearchQuery : ILocationQuery
{
    public string? City { get; set; }
    public string? Postcode { get; set; }
    public double? Lat { get; set; }
    public double? Lng { get; set; }
    public double? RadiusKm { get; set; }
    public Guid? RetailerId { get; set; }
    public int? Limit { get; set; }

    public const int DefaultLimit = 100;
    public const int MaxLimit = 200;
}

public sealed class StoreSearchQueryValidator : AbstractValidator<StoreSearchQuery>
{
    public StoreSearchQueryValidator()
    {
        this.AddLocationRules();
        RuleFor(x => x.Limit).InclusiveBetween(1, StoreSearchQuery.MaxLimit).When(x => x.Limit.HasValue);
    }
}
