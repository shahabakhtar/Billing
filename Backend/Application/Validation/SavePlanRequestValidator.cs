using Billing.Application.DTO;
using Billing.Application.Helpers;
using FluentValidation;

namespace Billing.Application.Validation;

public sealed class SavePlanRequestValidator : AbstractValidator<SavePlanRequest>
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 1000;
    public const int TrialDaysMax = 365;

    public SavePlanRequestValidator()
    {
        RuleFor(request => request.Name)
            .Cascade(CascadeMode.Stop)
            .Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage("Enter a plan name.")
            .Must(name => name.Trim().Length <= NameMaxLength).WithMessage($"Use at most {NameMaxLength} characters.");
        RuleFor(request => request.Description)
            .Must(description => (description ?? string.Empty).Trim().Length <= DescriptionMaxLength)
            .WithMessage($"Use at most {DescriptionMaxLength} characters.");
        RuleFor(request => request.Interval).IsInEnum().WithMessage("Choose monthly or yearly.");
        RuleFor(request => request.CurrentVersion!.SeatBillingModel)
            .IsInEnum().WithMessage("Choose per seat or bundle.")
            .When(request => request.CurrentVersion != null);
        RuleFor(request => request.CurrentVersion!.TrialDays)
            .InclusiveBetween(0, TrialDaysMax).WithMessage($"Enter 0 to {TrialDaysMax} days.")
            .When(request => request.CurrentVersion != null);
        RuleFor(request => request.Code)
            .Must(code => string.IsNullOrWhiteSpace(code) || code.Trim().Length <= PlanCode.MaxLength)
            .WithMessage($"Use at most {PlanCode.MaxLength} characters.");
    }
}
