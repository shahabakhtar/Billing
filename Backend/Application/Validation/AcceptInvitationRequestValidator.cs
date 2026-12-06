using Billing.Application.Common;
using Billing.Application.DTO;
using FluentValidation;

namespace Billing.Application.Validation;


public sealed class AcceptInvitationRequestValidator : AbstractValidator<AcceptInvitationRequest>
{
    public AcceptInvitationRequestValidator()
    {
        RuleFor(request => request.Password)
            .Cascade(CascadeMode.Stop)
            .Must(password => !string.IsNullOrEmpty(password)).WithMessage("Enter a password.")
            .MinimumLength(PasswordPolicy.MinLength).WithMessage($"Use at least {PasswordPolicy.MinLength} characters.")
            .MaximumLength(PasswordPolicy.MaxLength).WithMessage($"Use at most {PasswordPolicy.MaxLength} characters.");
    }
}
