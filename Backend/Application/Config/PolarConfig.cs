namespace Billing.Application.Config;

public sealed class PolarConfig
{
    public string BaseUrl { get; set; } = "https://api.polar.sh/v1/";
    public string AccessToken { get; set; } = string.Empty;
    public string WebhookSecret { get; set; } = string.Empty;
    public string ProductId { get; set; } = string.Empty;
    public string OrgSlug { get; set; } = string.Empty;
}
