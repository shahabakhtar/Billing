namespace Billing.WebApi.Attributes;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class OverrideRequiredPermissionsAttribute : Attribute
{
    public OverrideRequiredPermissionsAttribute(params string[] requiredPermissions)
    {
        RequiredPermissions = requiredPermissions;
    }

    public string[] RequiredPermissions { get; }
}
