# 05 — Entitlement service

**Status:** Not started  
**Depends on:** 02, 03, 04  
**Blocks:** 06, 08

## Goal

For the current tenant: is the feature on, what is the **purchased limit**, and what is **used**.  
Limits come from the subscribed **`BillingPlanVersion`** + Active **`TenantFeatureAdjustment`** rows — not from the latest catalog version.

**Seat = `users`.** Counter step = **1** (one user). Same for boards/projects.

## Interface

```csharp
public interface IEntitlementService
{
    Task<IReadOnlyList<EntitlementDto>> GetAsync(Guid tenantId);
    Task EnsureEnabledAsync(string featureCode);
    Task EnsureWithinLimitAsync(string featureCode, decimal additional = 1);
    Task EnsureSeatAvailableAsync(int additionalSeats = 1); // shorthand for users + 1
    Task<int> GetPurchasedLimitAsync(Guid tenantId, string featureCode);
}
```

`EntitlementDto`: `FeatureCode`, `Name`, `Kind`, `IsEnabled`, `Limit`, `Used`, `UnitLabel`, `IsAdjustable`.

For quota features, `Limit` = purchased limit (base + Active adjustments), `Used` = live count.

## Resolution

1. Load `IsCurrent` subscription → `BillingPlanVersion` + features.
2. No usable current sub → everything off except billing/login.
3. `PastDue` → reads ok; creates / `EnsureWithinLimit` fail.
4. Enabled from `BillingPlanFeature.IsEnabled`.
5. **Purchased limit:**
   - `users`: `IncludedSeats` + Active adjustments for `users` (cap with `AdditionalSeats` when set)
   - other Quota: `PlanFeature.Quantity` + Active adjustments for that feature
   - Boolean: no numeric limit
   - Metered (`storage`): plan quantity + usage counter
6. `EnsureWithinLimitAsync("users", 1)` / `EnsureSeatAvailableAsync(1)`: `userCount + 1 ≤ limit`
7. Same for `boards` / `projects` with `additional = 1` per create.
8. `PendingPayment` adjustments ignored. `TenantFeatureOverride` may still add non-purchased extras if used.

## Errors

| Exception | API code |
|-----------|----------|
| `FeatureNotEnabledException` | `feature_not_enabled` |
| `FeatureLimitExceededException` | `feature_limit_exceeded` |
| `SeatLimitExceededException` | `seat_limit_exceeded` (users shorthand) |

## Acceptance criteria

- [ ] Loads only current subscription’s version
- [ ] Users limit = IncludedSeats + Active user adjustments
- [ ] Boards/projects limits = Quantity + Active adjustments for that feature
- [ ] Each entity counts as 1
- [ ] Publishing a new plan version does not change a tenant still on the old version
- [ ] PastDue blocks creates

## Notes

Step 11 owns creating adjustments. Step 06 wires controllers.
