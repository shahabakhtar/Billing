namespace Billing.Application.Config;

/// <summary>How to reach Company Suits. Bound from the "Products:Suites" section.</summary>
public sealed class SuitesConfig
{
    public string BaseUrl { get; set; } = string.Empty;
    /// <summary>The same value as "Billing:SigningSecret" in Company Suits.</summary>
    public string SigningSecret { get; set; } = string.Empty;

    public bool IsValid => !string.IsNullOrWhiteSpace(SigningSecret)
        && Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
}
