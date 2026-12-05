using Billing.Core.Domain.Entities;

namespace Billing.WebApi.Attributes;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequirePortalAttribute : Attribute
{
    public RequirePortalAttribute(Portal portal)
    {
        Portal = portal;
    }

    public Portal Portal { get; }
}
