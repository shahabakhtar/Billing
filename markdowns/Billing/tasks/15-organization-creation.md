# 15 — Organization creation

**Status:** Partial  
**Depends on:** 00, 03  
**Blocks:** none

Create a company and its owner user together. The Owner role changes when the first subscription becomes active or inactive. This file is the record of the decisions made for that flow.

## Decisions

### Tenant stays small

`Tenant` is the identity every other row points at with `TenantId`. Do not put the company profile on it.

| On `Tenant` | |
|---|---|
| `Id` | Primary key. Default tenant stays `11111111-1111-1111-1111-111111111111` |
| `Name` | Company name |
| `Slug` | URL-safe identifier |
| `IsActive` | Company can sign in |
| `CreatedAt`, `UpdatedAt` | Audit |

Do not add `IsDeleted` until a query filter hides deleted tenants. Do not use `string?`. This project does not enable nullable reference types. An empty string means not set.

### Company profile is `TenantDetail`

One row per tenant. Create it in the same transaction as the tenant.

| On `TenantDetail` | |
|---|---|
| `TenantId` | Unique |
| `LegalName`, `RegistrationNumber` | Legal record |
| `Email`, `PhoneNumber`, `Website` | Contact |
| `AddressId` | Street address, stored as an `Address` row. This is not the billing country |
| `BillingCountryId` | `BillingCountry`. This picks the region, the currency, and the gateways |
| `LogoUrl` | Branding |
| `DefaultLanguage` | Not stored on `Settings` today |

### Settings stay where they are

`Settings` already stores `TimeZone`, `DefaultCurrency`, and the date and time formats, one row per tenant. Do not copy `TimeZone` onto `Tenant` or `TenantDetail`.

### Cash gateway

`cash` is a seeded gateway next to `stripe` and `polar`. Seeding only adds it to the catalog. It does not support seats, it is not the merchant of record, and it does not run a subscription checkout. There is no separate visibility flag.

`BillingGateway.IsCash` marks the cash path. Cash is `IsCash = true`. Stripe and Polar are `IsCash = false`, which is the online checkout path. One field covers both. Checkout does not redirect when the selected gateway is cash.

### The plan has to support that gateway

Checkout uses the gateways linked on the plan price (`BillingPlanPriceGateway`). A seeded gateway the price does not link is not a way to pay for that plan.

- Cash must be enabled on the region first (`BillingRegionGateway`).
- The plan price then selects it. That link is what makes the plan support Cash.
- A price that includes Cash does not also need Stripe or Polar. Cash can be the only gateway.
- A price that does not include Cash cannot be paid with Cash. It still needs Stripe or Polar.

### Checkout

The amount is calculated when the user pays, for every gateway that price supports. Stripe or Polar, when the price includes them, opens an instant checkout for that amount. Cash, when the price includes it, does not redirect. Plan create does not create a product in Stripe or Polar. External product linking is step 14, paused, and stays last. `ExternalProductId` and `ExternalPriceId` stay empty.

### Owner user

Creating the organization creates one user in the same transaction. That user is the owner of the company.

- The user belongs to the new `TenantId`.
- The user is assigned the Owner role for that tenant (`Roles.Owner`, code `owner`, client portal).
- `TenantDetail.OwnerUserId` points at that user.
- Do not reuse the default tenant's owner user.

### Owner transfer

`POST /api/users/transfer-owner` moves ownership. The caller must be the current owner. The body is the new user id and the role id the current owner should receive.

- The new user's `RoleId` becomes the Owner role, and `User.IsSuper` becomes true.
- The previous owner's `RoleId` becomes the role from the request, and `User.IsSuper` becomes false. That role must belong to the same company and must not be the Owner role.
- `TenantDetail.OwnerUserId` becomes the new user.
- Both users' cached permissions are refreshed from that company's role permissions.

### Owner role follows the enabled features

`TenantFeaturePermissionService.Apply(tenantId, enabledFeatureCodes)` is the only writer. Call it when the subscription becomes active, inactive, or the enabled features change. Do not create a second owner user.

Permissions are grouped in `FeaturePermissions`. Each billing feature code owns a list of permission names. Users, roles, and settings stay on the owner and are not tied to the `users` seat feature.

| Role | Feature added | Feature removed |
|---|---|---|
| Owner (`IsSuper`, code `owner`) | Receives every permission in that feature group | Loses every permission in that feature group |
| Any other role on that tenant | Unchanged. An admin assigns the new permissions | Loses every permission in that feature group |

A feature in the list gives the owner the whole group. A feature missing from the list removes that group from the owner and from every normal role. Permissions that are not in a feature group are left as they are.

## What to create

In one transaction:

1. `Tenant`
2. `TenantDetail`, including `BillingCountryId`
3. `Settings` for that tenant, with timezone and currency taken from the billing region when the caller did not pass them
4. The owner user, assigned to that tenant's Owner role, with `TenantDetail.OwnerUserId` set to that user

The subscription itself is a later step. Organization creation does not open checkout and does not mark the subscription paid.

`POST /api/admin/organizations/paginated` lists companies for the admin page. Search covers name and slug. The active filter uses `isActive`.

## Acceptance criteria

- [x] A new company has one `Tenant`, one `TenantDetail`, and one `Settings` row
- [x] `BillingCountryId` points at a catalog country
- [x] Timezone is stored only on `Settings`
- [x] The owner user exists on that tenant and has the Owner role
- [x] `TenantDetail.OwnerUserId` is that user, and ownership can be transferred to another user in the company
- [x] Transfer sets the new user to the Owner role and `IsSuper`, and sets the previous owner to the role sent with the request
- [ ] An active first subscription sets the Owner role from the plan's enabled features
- [ ] An inactive first subscription removes paid-module permissions from that Owner role
- [ ] A plan supports Cash only when that price links the Cash gateway
- [ ] A price that links Cash does not require Stripe or Polar
- [ ] A price that does not link Cash cannot be paid with Cash
