namespace Billing.Application.Config;

/// <summary>Where the admin portal (the Vue app) is served; links in emails point here.</summary>
public class AdminPortalConfig
{
    /// <summary>Absolute http(s) base URL of the admin portal, e.g. https://billing.example.com.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>The link an invited admin opens to set a password.</summary>
    public string AcceptInvitationLink(string token)
        => $"{Url.TrimEnd('/')}/accept-invitation?token={Uri.EscapeDataString(token)}";

    public string ResetPasswordLink(string token)
        => $"{Url.TrimEnd('/')}/reset-password?token={Uri.EscapeDataString(token)}";

    public string ForgotPasswordLink() => $"{Url.TrimEnd('/')}/forgot-password";

    /// <summary>Public page where a customer can review and pay a Polar invoice.</summary>
    public string PayLink(Guid invoiceId) => $"{Url.TrimEnd('/')}/pay/{invoiceId}";
    public string OrganizationLink(Guid organizationId) => $"{Url.TrimEnd('/')}/admin/organizations/{organizationId}";
    public string PaymentSuccessUrl() => $"{Url.TrimEnd('/')}/payment/success";
}
