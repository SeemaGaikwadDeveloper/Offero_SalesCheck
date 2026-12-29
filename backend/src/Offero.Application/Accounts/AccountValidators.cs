using FluentValidation;
using Offero.Domain.Common;

namespace Offero.Application.Accounts;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(256).EmailAddress();
        RuleFor(x => x.Password).NotEmpty().MaximumLength(256);
        RuleFor(x => x.DisplayName).MaximumLength(80);
        RuleFor(x => x.PreferredLocale).Must(Locales.IsSupported).WithMessage("Use de or en.");
    }
}

public sealed class EmailRequestValidator : AbstractValidator<EmailRequest>
{
    public EmailRequestValidator() => RuleFor(x => x.Email).NotEmpty().MaximumLength(256).EmailAddress();
}

public sealed class ConfirmEmailRequestValidator : AbstractValidator<ConfirmEmailRequest>
{
    public ConfirmEmailRequestValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Token).NotEmpty().MaximumLength(2000);
    }
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Token).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.NewPassword).NotEmpty().MaximumLength(256);
    }
}

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(x => x.DisplayName).MaximumLength(80);
        RuleFor(x => x.PreferredLocale).Must(Locales.IsSupported).WithMessage("Use de or en.");
    }
}

public sealed class DeleteAccountRequestValidator : AbstractValidator<DeleteAccountRequest>
{
    public DeleteAccountRequestValidator() => RuleFor(x => x.Password).NotEmpty();
}

public sealed class OptInConfirmRequestValidator : AbstractValidator<OptInConfirmRequest>
{
    public OptInConfirmRequestValidator() => RuleFor(x => x.Token).NotEmpty().MaximumLength(200);
}

public sealed class AlertPreferencesInputValidator : AbstractValidator<AlertPreferencesInput>
{
    public AlertPreferencesInputValidator()
    {
        RuleFor(x => x.EndingSoonHours).InclusiveBetween(1, 72);
        RuleFor(x => x.Frequency).IsInEnum();
        RuleFor(x => x.DigestHour).InclusiveBetween(0, 23);
        RuleFor(x => x.MinDiscountPct).InclusiveBetween(1, 90).When(x => x.MinDiscountPct.HasValue);
        RuleFor(x => x.HomePostcode).Matches("^[0-9]{5}$").When(x => !string.IsNullOrEmpty(x.HomePostcode))
            .WithMessage("Postcode must have 5 digits.");
        RuleFor(x => x.RadiusKm).InclusiveBetween(1, 50);
        RuleFor(x => x.MaxEmailsPerDay).InclusiveBetween(1, 10);
        RuleFor(x => x.CategoryIds).Must(c => c!.Count <= 20).When(x => x.CategoryIds is not null);
        RuleForEach(x => x.SaleTypes).IsInEnum();
    }
}
