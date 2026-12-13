using Billing.Application.DTO;
using FluentValidation;

namespace Billing.Application.Validation;

public sealed class CreateOrganizationRequestValidator : AbstractValidator<CreateOrganizationRequest>
{
    public const int NameMaxLength = 200;
    public const int PersonNameMaxLength = 100;
    public const int EmailMaxLength = 320;
    public const int PhoneMaxLength = 30;
    public const int TextMaxLength = 200;
    public const int MaxExtras = 50;

    public CreateOrganizationRequestValidator()
    {
        RuleFor(request => request.Name)
            .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage("Enter the organization's name.")
            .MaximumLength(NameMaxLength).WithMessage($"Keep the name to {NameMaxLength} characters.");
        RuleFor(request => request.LegalName)
            .MaximumLength(NameMaxLength).WithMessage($"Keep the legal name to {NameMaxLength} characters.");
        RuleFor(request => request.RegistrationNumber)
            .MaximumLength(PersonNameMaxLength).WithMessage($"Keep the registration number to {PersonNameMaxLength} characters.");
        RuleFor(request => request.Email)
            .MaximumLength(EmailMaxLength).WithMessage($"Keep the email to {EmailMaxLength} characters.")
            .Must(value => string.IsNullOrWhiteSpace(value) || EmailFormat.IsValid(value)).WithMessage("Enter an email like name@company.com.");
        RuleFor(request => request.PhoneNumber)
            .MaximumLength(PhoneMaxLength).WithMessage($"Keep the phone number to {PhoneMaxLength} characters.");
        RuleFor(request => request.Website)
            .MaximumLength(TextMaxLength).WithMessage($"Keep the website to {TextMaxLength} characters.");
        RuleFor(request => request.CountryCode)
            .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage("Choose a country.");
        RuleFor(request => request.CompanySize)
            .NotNull().WithMessage("Choose the company size.")
            .IsInEnum().WithMessage("Choose the company size.");
        RuleFor(request => request.Industry)
            .NotNull().WithMessage("Choose an industry.")
            .IsInEnum().WithMessage("Choose an industry.");
        RuleFor(request => request.ReferralSource)
            .IsInEnum().WithMessage("Choose how they heard about us from the list.");
        RuleFor(request => request.Address!.Line1).MaximumLength(TextMaxLength).WithMessage($"Keep the address line to {TextMaxLength} characters.")
            .When(request => request.Address != null);
        RuleFor(request => request.Address!.Line2).MaximumLength(TextMaxLength).WithMessage($"Keep the address line to {TextMaxLength} characters.")
            .When(request => request.Address != null);
        RuleFor(request => request.Address!.City).MaximumLength(PersonNameMaxLength).WithMessage($"Keep the city to {PersonNameMaxLength} characters.")
            .When(request => request.Address != null);
        RuleFor(request => request.Address!.State).MaximumLength(PersonNameMaxLength).WithMessage($"Keep the state to {PersonNameMaxLength} characters.")
            .When(request => request.Address != null);
        RuleFor(request => request.Address!.PostalCode).MaximumLength(PhoneMaxLength).WithMessage($"Keep the postal code to {PhoneMaxLength} characters.")
            .When(request => request.Address != null);
        RuleFor(request => request.Owner.FirstName)
            .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage("Enter the owner's first name.")
            .MaximumLength(PersonNameMaxLength).WithMessage($"Keep the first name to {PersonNameMaxLength} characters.");
        RuleFor(request => request.Owner.LastName)
            .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage("Enter the owner's last name.")
            .MaximumLength(PersonNameMaxLength).WithMessage($"Keep the last name to {PersonNameMaxLength} characters.");
        RuleFor(request => request.Owner.Email)
            .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage("Enter the owner's email.")
            .MaximumLength(EmailMaxLength).WithMessage($"Keep the email to {EmailMaxLength} characters.")
            .Must(EmailFormat.IsValid).WithMessage("Enter an email like name@company.com.");
        RuleFor(request => request.PlanId)
            .NotEmpty().WithMessage("Choose a plan.");
        RuleFor(request => request.Extras)
            .Must(extras => extras.Count <= MaxExtras).WithMessage("Too many extras.")
            .Must(extras => extras.Select(extra => extra.ApplicationFeatureId).Distinct().Count() == extras.Count)
            .WithMessage("Each feature can be listed once in the extras.");
    }
}
