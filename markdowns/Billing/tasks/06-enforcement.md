# 06 — API enforcement

**Status:** Not started  
**Depends on:** 05  
**Blocks:** 11

## Goal

The server rejects calls the tenant has not paid for. The UI is not the gate.

## Feature on or off

`RequiresFeatureAttribute` with a feature code, checked after auth (same pipeline area as permission middleware).

| Feature code | Controllers |
|--------------|-------------|
| `leaves` | Leave controllers |
| `attendance` | Attendance, shifts, rotations |
| `reimbursements` | Reimbursement controllers |
| `projects` | `ProjectsController` |
| `boards` | Board / ticket controllers |
| `assets` | Asset controllers |
| `jobs` | Job controllers |
| `calendar` | Calendar controllers |
| `evaluations` | Evaluation controllers |
| `resourcing` | `ResourcingController` |
| `integrations` | Integrations, ZKTeco, Timelinks |

Return `403` + `feature_not_enabled`. Billing and auth endpoints skip the attribute.

## Seats and quotas

Call on the **create** path only:

| Action | Check |
|--------|-------|
| Create user | `EnsureWithinLimitAsync("users", 1)` — seat = users feature |
| Create board | `EnsureWithinLimitAsync("boards", 1)` when quota |
| Create project | `EnsureWithinLimitAsync("projects", 1)` |
| Create employee | `employees` if separate quota, else often tied to org not seats |
| Save file | `storage` by size in MB |

Enforcement chain:

```text
Entitlements → purchasedLimit(feature) → liveCount(feature) → API access
// each new user/board/project counts as 1
```

Return `403` + `feature_limit_exceeded` or `seat_limit_exceeded` with `limit` and `used`.

## Acceptance criteria

- [ ] Tenant without `leaves` gets `403` on leave APIs
- [ ] User create fails at purchased **users** limit
- [ ] Board/project create fails at their purchased limits
- [ ] Limits rise only after mid-cycle adjustment is **Paid**
- [ ] PendingPayment does not raise limits
- [ ] File save fails when storage would exceed
- [ ] Default unrestricted tenant is not blocked

## Notes

Ship only after step 03. Without the default subscription, the current company locks out.
