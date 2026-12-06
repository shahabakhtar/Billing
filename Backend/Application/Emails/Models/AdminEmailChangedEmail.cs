namespace Billing.Application.Emails;

/// <summary>Sent to the old address when an admin's email is changed. Template: AdminEmailChanged.razor.</summary>
public sealed record AdminEmailChangedEmail(string FirstName, string ChangedBy, string NewEmail) : IEmailModel;
