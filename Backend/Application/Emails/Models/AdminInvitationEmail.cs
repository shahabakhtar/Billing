namespace Billing.Application.Emails;

/// <summary>Invites a new admin to the admin portal. Template: Infrastructure/Emails/Templates/AdminInvitation.razor.</summary>
/// <param name="FirstName">The invited admin's first name.</param>
/// <param name="InviterName">Who sent the invitation.</param>
/// <param name="RoleName">The role the admin will have.</param>
/// <param name="Note">Optional personal note from the inviter.</param>
/// <param name="AcceptLink">Absolute http(s) link to the accept-invitation page, with the token.</param>
/// <param name="ExpiresInDays">How long the link works.</param>
public sealed record AdminInvitationEmail(
    string FirstName,
    string InviterName,
    string RoleName,
    string? Note,
    string AcceptLink,
    int ExpiresInDays) : IEmailModel;
