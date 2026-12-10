using Billing.Application.DTO;
using Billing.Core.Domain.Billing;
using FluentValidation;

namespace Billing.Application.Validation;

public sealed class SaveRegionRequestValidator : AbstractValidator<SaveRegionRequest>
{
    public const int NameMaxLength = 100;

    public SaveRegionRequestValidator()
    {
        RuleFor(request => request.Name)
            .Cascade(CascadeMode.Stop)
            .Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage("Enter a region name.")
            .Must(name => name.Trim().Length <= NameMaxLength).WithMessage($"Use at most {NameMaxLength} characters.");
        RuleFor(request => request.Currency).Must(CurrencyCatalog.IsSelectable).WithMessage("Choose a currency from the list.");
        RuleFor(request => request.IsActive)
            .Must((request, isActive) => isActive || !request.IsDefault)
            .WithMessage("The default region must be active.");
    }
}
