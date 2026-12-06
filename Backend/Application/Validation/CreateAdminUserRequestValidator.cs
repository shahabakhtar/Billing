using Billing.Application.DTO;
using FluentValidation;

namespace Billing.Application.Validation;

public sealed class CreateAdminUserRequestValidator : AbstractValidator<CreateAdminUserRequest>
{
    public const int NameMaxLength = 100;
    public const int EmailMaxLength = 320;
    public const int PhoneMaxLength = 30;
    public const int NoteMaxLength = 500;

    public CreateAdminUserRequestValidator()
    {
        RuleFor(request => request.FirstName)
            .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage("Enter a first name.")
            .MaximumLength(NameMaxLength).WithMessage($"Keep the first name to {NameMaxLength} characters.");
        RuleFor(request => request.LastName)
            .MaximumLength(NameMaxLength).WithMessage($"Keep the last name to {NameMaxLength} characters.");
        RuleFor(request => request.Email)
            .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage("Enter a work email.")
            .MaximumLength(EmailMaxLength).WithMessage($"Keep the email to {EmailMaxLength} characters.")
            .Must(BeAnEmail).WithMessage("Enter an email like name@company.com.");
        RuleFor(request => request.Title)
            .MaximumLength(NameMaxLength).WithMessage($"Keep the job title to {NameMaxLength} characters.");
        RuleFor(request => request.PhoneNumber)
            .MaximumLength(PhoneMaxLength).WithMessage($"Keep the phone number to {PhoneMaxLength} characters.");
        RuleFor(request => request.TimeZone)
            .Must(BeATimeZone).WithMessage("Choose a time zone from the list.");
        RuleFor(request => request.RoleId)
            .NotEmpty().WithMessage("Choose a role.");
        RuleFor(request => request.Note)
            .MaximumLength(NoteMaxLength).WithMessage($"Keep the note to {NoteMaxLength} characters.");
    }

    /// <summary>One @ with text on both sides and a dot in the domain; no spaces.</summary>
    private static bool BeAnEmail(string? value)
    {
        var email = value?.Trim() ?? string.Empty;
        var at = email.IndexOf('@');
        return at > 0
            && at == email.LastIndexOf('@')
            && email.IndexOf('.', at) > at + 1
            && !email.EndsWith('.')
            && !email.Any(char.IsWhiteSpace);
    }

    /// <summary>Empty (meaning UTC) or an IANA time zone id such as Asia/Karachi.</summary>
    private static bool BeATimeZone(string? value)
        => string.IsNullOrWhiteSpace(value)
            || value.Trim() == "UTC"
            || TimeZoneInfo.TryConvertIanaIdToWindowsId(value.Trim(), out _);
}
