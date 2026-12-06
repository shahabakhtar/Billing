using Billing.Application.DTO;
using FluentValidation;

namespace Billing.Application.Validation;


public sealed class AcceptInvitationRequestValidator : AbstractValidator<AcceptInvitationRequest>
{
    public AcceptInvitationRequestValidator()
    {
        RuleFor(request => request.Password).NewPassword();
    }
}
