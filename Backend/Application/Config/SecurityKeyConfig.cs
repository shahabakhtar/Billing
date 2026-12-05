namespace Billing.Application.Config;

public class SecurityKeyConfig
{
    public string SecurityKeyName { get; set; } = "X-Authorization";
    public string SecurityKeyValue { get; set; } = string.Empty;
}
