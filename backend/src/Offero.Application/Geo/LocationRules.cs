using FluentValidation;

namespace Offero.Application.Geo;

/// <summary>Shared rules for requests that accept lat/lng, postcode, city and radius.</summary>
public interface ILocationQuery
{
    string? City { get; }
    string? Postcode { get; }
    double? Lat { get; }
    double? Lng { get; }
    double? RadiusKm { get; }
}

public static class LocationRules
{
    public const double DefaultRadiusKm = 5;
    public const double MinRadiusKm = 0.5;
    public const double MaxRadiusKm = 50;

    public static void AddLocationRules<T>(this AbstractValidator<T> validator) where T : ILocationQuery
    {
        validator.RuleFor(x => x.Lat).InclusiveBetween(-90.0, 90.0).When(x => x.Lat.HasValue);
        validator.RuleFor(x => x.Lng).InclusiveBetween(-180.0, 180.0).When(x => x.Lng.HasValue);
        validator.RuleFor(x => x.Lat).NotNull().When(x => x.Lng.HasValue).WithMessage("lat and lng must be given together.");
        validator.RuleFor(x => x.Lng).NotNull().When(x => x.Lat.HasValue).WithMessage("lat and lng must be given together.");
        validator.RuleFor(x => x.Postcode).Matches("^[0-9]{5}$").When(x => x.Postcode is not null)
            .WithMessage("postcode must be a 5-digit German postcode.");
        validator.RuleFor(x => x.City).Matches("^[a-z0-9-]{2,64}$").When(x => x.City is not null);
        validator.RuleFor(x => x.RadiusKm).InclusiveBetween(MinRadiusKm, MaxRadiusKm).When(x => x.RadiusKm.HasValue);
    }
}
