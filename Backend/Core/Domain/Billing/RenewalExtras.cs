namespace Billing.Core.Domain.Billing;

/// <summary>How many extras of one feature a renewal charges (see "Renewal and non-payment" in the roadmap).</summary>
public static class RenewalExtras
{
    /// <param name="Quantity">Extras to charge, in whole packs.</param>
    /// <param name="Fits">False when the customer's usage needs more extras than the plan allows.</param>
    public sealed record Result(int Quantity, bool Fits);

    /// <param name="held">Extras the customer holds now.</param>
    /// <param name="step">The pack size.</param>
    /// <param name="maxAdditional">The most extras the plan sells.</param>
    /// <param name="neededByUsage">Extras the customer's usage needs, or null when usage is not counted yet.</param>
    public static Result For(int held, int step, int maxAdditional, int? neededByUsage = null)
    {
        step = Math.Max(1, step);
        var allowed = Math.Max(0, maxAdditional) / step * step;
        var kept = Math.Min(Math.Max(0, held) / step * step, allowed);
        var needed = neededByUsage is > 0 ? (neededByUsage.Value + step - 1) / step * step : 0;
        return needed > allowed ? new Result(kept, false) : new Result(Math.Max(kept, needed), true);
    }
}
