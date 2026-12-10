using Billing.Application.DTO;
using Billing.Core.Domain.Entities;
using FluentValidation;

namespace Billing.Application.Validation;

public sealed class DisableFeatureRequestValidator : AbstractValidator<DisableFeatureRequest>
{
    public const int MessageMaxLength = 500;

    public DisableFeatureRequestValidator()
    {
        RuleFor(request => request.Reason).NotNull().WithMessage("Choose a reason.");
        RuleFor(request => request.Message)
            .Must(message => !string.IsNullOrWhiteSpace(message))
            .When(request => request.Reason == FeatureDisabledReason.Other)
            .WithMessage("Enter a message for customers when the reason is Other.");
        RuleFor(request => request.Message)
            .Must(message => message!.Trim().Length <= MessageMaxLength)
            .When(request => !string.IsNullOrWhiteSpace(request.Message))
            .WithMessage($"Use at most {MessageMaxLength} characters.");
    }
}
