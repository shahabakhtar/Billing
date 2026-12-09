using Billing.Application.DTO;
using FluentValidation;

namespace Billing.Application.Validation;

public sealed class SaveRegionRequestValidator : AbstractValidator<SaveRegionRequest>
{
    public const int CodeMaxLength = 20;
    public const int NameMaxLength = 100;

    public SaveRegionRequestValidator()
    {
        RuleFor(request => request.Code)
            .Cascade(CascadeMode.Stop)
            .Must(code => !string.IsNullOrWhiteSpace(code)).WithMessage("Enter a region code.")
            .Must(code => code.Trim().Length <= CodeMaxLength).WithMessage($"Use at most {CodeMaxLength} characters.")
            .Matches("^\\s*[A-Za-z0-9-]+\\s*$").WithMessage("Use letters, digits and hyphens only.");
        RuleFor(request => request.Name)
            .Cascade(CascadeMode.Stop)
            .Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage("Enter a region name.")
            .Must(name => name.Trim().Length <= NameMaxLength).WithMessage($"Use at most {NameMaxLength} characters.");
        RuleFor(request => request.Currency).IsInEnum().WithMessage("Choose a currency from the list.");
        RuleFor(request => request.SortOrder).GreaterThanOrEqualTo(0).WithMessage("Use 0 or more.");
        RuleFor(request => request.IsActive)
            .Must((request, isActive) => isActive || !request.IsDefault)
            .WithMessage("The default region must be active.");
    }
}
