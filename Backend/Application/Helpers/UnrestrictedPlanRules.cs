using Billing.Application.Exceptions;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Helpers;

public static class UnrestrictedPlanRules
{
    public static void ThrowIfUnrestricted(BillingPlan plan)
    {
        if (plan.IsUnrestricted)
            throw new UserVisibleException($"{plan.Name} is our internal plan. It can't be edited, repriced, published, switched off or deleted.");
    }
}
