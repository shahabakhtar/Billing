using Billing.Application.DTO;
using FluentValidation;

namespace Billing.Application.Validation;

public sealed class SaveRoleRequestValidator : AbstractValidator<SaveRoleRequest>
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 500;

    public SaveRoleRequestValidator()
    {
        RuleFor(request => request.Name)
            .Cascade(CascadeMode.Stop)
            .Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage("Enter a role name.")
            .Must(name => name.Trim().Length <= NameMaxLength).WithMessage($"Use at most {NameMaxLength} characters.");
        RuleFor(request => request.Description)
            .Must(description => description == null || description.Trim().Length <= DescriptionMaxLength)
            .WithMessage($"Use at most {DescriptionMaxLength} characters.");
    }
}
