using System.Text.Json;
using FluentValidation;
using Offero.Application.Common;

namespace Offero.Application.Imports;

public sealed class DataSourceInputValidator : AbstractValidator<DataSourceInput>
{
    public DataSourceInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().Length(2, 120);
        RuleFor(x => x.ConnectorType).NotEmpty().MaximumLength(64);
        RuleFor(x => x.RetailerId).NotEmpty();
        RuleFor(x => x.Configuration).Must(c => c.ValueKind == JsonValueKind.Object)
            .WithMessage("Configuration must be a JSON object.");
        RuleFor(x => x.ScheduleCron).Must(CronSchedule.IsValid).When(x => !string.IsNullOrWhiteSpace(x.ScheduleCron))
            .WithMessage("Use a 5-field cron expression (e.g. \"0 */6 * * *\") that runs at most every 5 minutes.");
        RuleFor(x => x.TermsNotes).MaximumLength(2000);
    }
}

public sealed class MergeDuplicateInputValidator : AbstractValidator<MergeDuplicateInput>
{
    public MergeDuplicateInputValidator() => RuleFor(x => x.KeepSaleId).NotEmpty();
}
