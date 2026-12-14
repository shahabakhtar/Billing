using Billing.Application.DTO;
using FluentValidation;

namespace Billing.Application.Validation;

public sealed class SaveCompanyProfileRequestValidator : AbstractValidator<SaveCompanyProfileRequest>
{
    private const int NameMaxLength = CreateOrganizationRequestValidator.NameMaxLength;
    private const int ShortMaxLength = CreateOrganizationRequestValidator.PersonNameMaxLength;
    private const int EmailMaxLength = CreateOrganizationRequestValidator.EmailMaxLength;
    private const int PhoneMaxLength = CreateOrganizationRequestValidator.PhoneMaxLength;
    private const int TextMaxLength = CreateOrganizationRequestValidator.TextMaxLength;

    public SaveCompanyProfileRequestValidator()
    {
        RuleFor(request => request.Name)
            .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage("Enter the company name.")
            .MaximumLength(NameMaxLength).WithMessage($"Keep the name to {NameMaxLength} characters.");
        RuleFor(request => request.LegalName)
            .MaximumLength(NameMaxLength).WithMessage($"Keep the legal name to {NameMaxLength} characters.");
        RuleFor(request => request.RegistrationNumber)
            .MaximumLength(ShortMaxLength).WithMessage($"Keep the registration number to {ShortMaxLength} characters.");
        RuleFor(request => request.Email)
            .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage("Enter the billing email.")
            .MaximumLength(EmailMaxLength).WithMessage($"Keep the email to {EmailMaxLength} characters.")
            .Must(value => string.IsNullOrWhiteSpace(value) || EmailFormat.IsValid(value)).WithMessage("Enter an email like name@company.com.");
        RuleFor(request => request.PhoneNumber)
            .MaximumLength(PhoneMaxLength).WithMessage($"Keep the phone number to {PhoneMaxLength} characters.");
        RuleFor(request => request.Website)
            .MaximumLength(TextMaxLength).WithMessage($"Keep the website to {TextMaxLength} characters.");

        When(request => HasAddress(request.Address), () =>
        {
            RuleFor(request => request.Address!.Line1)
                .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage("Enter the first address line, or clear the address.")
                .MaximumLength(TextMaxLength).WithMessage($"Keep the address line to {TextMaxLength} characters.");
            RuleFor(request => request.Address!.Line2)
                .MaximumLength(TextMaxLength).WithMessage($"Keep the address line to {TextMaxLength} characters.");
            RuleFor(request => request.Address!.City)
                .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage("Enter the city, or clear the address.")
                .MaximumLength(ShortMaxLength).WithMessage($"Keep the city to {ShortMaxLength} characters.");
            RuleFor(request => request.Address!.State)
                .MaximumLength(ShortMaxLength).WithMessage($"Keep the state to {ShortMaxLength} characters.");
            RuleFor(request => request.Address!.PostalCode)
                .MaximumLength(PhoneMaxLength).WithMessage($"Keep the postal code to {PhoneMaxLength} characters.");
        });
    }

    public static bool HasAddress(OrganizationAddressRequest? address)
        => address != null && new[] { address.Line1, address.Line2, address.City, address.State, address.PostalCode }
            .Any(value => !string.IsNullOrWhiteSpace(value));
}
