namespace Billing.WebApi.Attributes;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequiredPermissionsAttribute : Attribute
{
    public RequiredPermissionsAttribute(params string[] requiredPermissions)
        : this(false, requiredPermissions)
    {
    }

    public RequiredPermissionsAttribute(bool requireAll, params string[] requiredPermissions)
    {
        RequiredPermissions = requiredPermissions;
        RequireAll = requireAll;
    }

    public string[] RequiredPermissions { get; }
    public bool RequireAll { get; set; }
}
