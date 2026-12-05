# Billing structure

An organization is a `Tenant` plus `TenantDetail` and `Settings`. A plan is the catalog below. Assigning a plan stores one `TenantSubscription` with the chosen plan, version, price, and the price amounts. Features and lines stay on the plan. Later price edits do not change the amount stored on an existing subscription.

## Organization

### Tenant

```csharp
using Suite360.Core.Domain.Common;

namespace Suite360.Core.Domain.Entities;

public class Tenant : IEntity
{
    public static readonly Guid DefaultTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public Guid Id { get; set; }
    public string Name { get; set; }
    public string Slug { get; set; }
    public string Favicon { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
```

### TenantDetail

```csharp
using Suite360.Core.Domain.Common;

namespace Suite360.Core.Domain.Entities;

public class TenantDetail : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; }
    public Guid? OwnerUserId { get; set; }
    public User OwnerUser { get; set; }

    public string LegalName { get; set; }
    public string RegistrationNumber { get; set; }
    public string Email { get; set; }
    public string PhoneNumber { get; set; }
    public string Website { get; set; }

    public Guid? AddressId { get; set; }
    public Address Address { get; set; }

    public string CountryCode { get; set; }
    public Country Country { get; set; }

    public string LogoUrl { get; set; }
    public string DefaultLanguage { get; set; }
}
```

The company address is an `Address` row (`Street`, `Street2`, `City`, `State`, `Zip`, `Country`). `CountryCode` is the catalog country and does not change after create. Plan prices are resolved from that country's region, or from the default region when the country is not assigned.

### Settings

```csharp
using Suite360.Core.Domain.Common;
using Suite360.Core.Domain.Constants;

namespace Suite360.Core.Domain.Entities;

public class Settings : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }

    public MonthOfYear LeaveMonthStart { get; set; }
    public MonthOfYear LeaveMonthEnd { get; set; }
    public Currency DefaultCurrency { get; set; }
    public string TimeZone { get; set; }
    public string DateFormat { get; set; }
    public string TimeFormat { get; set; }
    public string DateTimeFormat { get; set; }

    public int EvaluationGenerationDay { get; set; }
    public TimeOnly EvaluationReminderTime { get; set; }

    public DateTime? UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}
```

Time zone and currency stay on `Settings`.

## Plan catalog

### Enums

```csharp
namespace Suite360.Core.Domain.Entities;

public enum BillingFeatureKind
{
    Boolean = 0,
    Quota = 1,
    Metered = 2,
}

public enum SeatBillingModel
{
    PerSeat = 0,
    SeatBundle = 1,
}

public enum BillingInterval
{
    Monthly = 0,
    Quarterly = 1,
    Yearly = 2,
}

public enum BillingPlanVersionStatus
{
    Draft = 0,
    Published = 1,
    Retired = 2,
}

public enum GatewaySyncStatus
{
    Pending = 0,
    Processing = 1,
    Synced = 2,
    Failed = 3,
}
```

### Country

ISO country list. `Code` is the key. A billing country links here by `CountryCode`.

```csharp
namespace Suite360.Core.Domain.Entities;

public class Country
{
    public string Code { get; set; }
    public string Name { get; set; }
}
```

### BillingRegion

```csharp
using Suite360.Core.Domain.Common;
using Suite360.Core.Domain.Constants;

namespace Suite360.Core.Domain.Entities;

public class BillingRegion : IEntity
{
    public Guid Id { get; set; }
    public string Code { get; set; }
    public string Name { get; set; }
    public Currency Currency { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; }
    public int SortOrder { get; set; }

    public List<BillingCountry> Countries { get; set; } = new();
    public List<BillingRegionGateway> Gateways { get; set; } = new();
}
```

### BillingCountry

```csharp
using Suite360.Core.Domain.Common;

namespace Suite360.Core.Domain.Entities;

public class BillingCountry : IEntity
{
    public Guid Id { get; set; }
    public string Code { get; set; }
    public string Name { get; set; }
    public Guid BillingRegionId { get; set; }
    public BillingRegion Region { get; set; }
    public string CountryCode { get; set; }
    public Country Country { get; set; }
    public bool IsActive { get; set; } = true;
}
```

### BillingGateway

```csharp
using Suite360.Core.Domain.Common;

namespace Suite360.Core.Domain.Entities;

public class BillingGateway : IEntity
{
    public Guid Id { get; set; }
    public string Code { get; set; }
    public string Name { get; set; }
    public bool SupportsSeats { get; set; }
    public bool IsMerchantOfRecord { get; set; }
    public bool SupportsSubscriptions { get; set; }
    public bool IsCash { get; set; }
    public bool IsActive { get; set; } = true;
}
```

`IsCash` is the cash path. Stripe and Polar are `IsCash = false`.

### BillingRegionGateway

```csharp
using Suite360.Core.Domain.Common;

namespace Suite360.Core.Domain.Entities;

public class BillingRegionGateway : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingRegionId { get; set; }
    public BillingRegion Region { get; set; }
    public Guid BillingGatewayId { get; set; }
    public BillingGateway Gateway { get; set; }
    public bool IsEnabled { get; set; } = true;
    public int SortOrder { get; set; }
}
```

### BillingFeature

```csharp
using Suite360.Core.Domain.Common;

namespace Suite360.Core.Domain.Entities;

public class BillingFeature : IEntity
{
    public Guid Id { get; set; }
    public string Code { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public BillingFeatureKind Kind { get; set; }
    public string UnitLabel { get; set; }
    public bool IsMandatory { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}
```

### BillingPlan

```csharp
using Suite360.Core.Domain.Common;

namespace Suite360.Core.Domain.Entities;

public class BillingPlan : IEntity
{
    public Guid Id { get; set; }
    public string Code { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public BillingInterval Interval { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsPublic { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public List<BillingPlanVersion> Versions { get; set; } = new();
    public List<BillingPlanLine> Lines { get; set; } = new();
}
```

### BillingPlanVersion

One version is edited in place. Seats, trial, features, and prices live here.

```csharp
using Suite360.Core.Domain.Common;

namespace Suite360.Core.Domain.Entities;

public class BillingPlanVersion : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanId { get; set; }
    public BillingPlan Plan { get; set; }

    public int VersionNumber { get; set; }
    public BillingPlanVersionStatus Status { get; set; }
    public bool IsCurrent { get; set; }

    public SeatBillingModel SeatBillingModel { get; set; }
    public int TrialDays { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? PublishedAt { get; set; }

    public List<BillingPlanFeature> Features { get; set; } = new();
    public List<BillingPlanPrice> Prices { get; set; } = new();

    public byte[] RowVersion { get; set; }
}
```

### BillingPlanFeature

```csharp
using Suite360.Core.Domain.Common;

namespace Suite360.Core.Domain.Entities;

public class BillingPlanFeature : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanVersionId { get; set; }
    public BillingPlanVersion Version { get; set; }
    public Guid BillingFeatureId { get; set; }
    public BillingFeature Feature { get; set; }

    public bool IsEnabled { get; set; }
    public int? Quantity { get; set; }
    public bool IsAdjustable { get; set; }
    public int? MaxAdditionalQuantity { get; set; }
    public int? AdjustmentMultiple { get; set; }
    public decimal? ExtraUnitAmount { get; set; }
}
```

`ExtraUnitAmount` on this row is a catalog hint. The amount copied onto a subscription comes from `BillingPlanPriceFeatureExtra`, or from `BillingPlanPrice.ExtraSeatAmount` when the feature is users.

### BillingPlanLine

Bullets on the plan.

```csharp
using Suite360.Core.Domain.Common;

namespace Suite360.Core.Domain.Entities;

public class BillingPlanLine : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanId { get; set; }
    public BillingPlan BillingPlan { get; set; }

    public int SortOrder { get; set; }
    public string Text { get; set; }
    public bool IsHighlighted { get; set; }
}
```

### BillingPlanPrice

The billing interval lives on `BillingPlan`. One active price is allowed per region.

```csharp
using Suite360.Core.Domain.Common;
using Suite360.Core.Domain.Constants;

namespace Suite360.Core.Domain.Entities;

public class BillingPlanPrice : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanVersionId { get; set; }
    public BillingPlanVersion Version { get; set; }
    public Guid BillingRegionId { get; set; }
    public BillingRegion Region { get; set; }

    public Currency Currency { get; set; }
    public decimal Amount { get; set; }
    public decimal? ExtraSeatAmount { get; set; }

    public bool IsActive { get; set; }
    public bool IsFeatured { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeactivatedAt { get; set; }

    public List<BillingPlanPriceGateway> Gateways { get; set; } = new();
    public List<BillingPlanPriceFeatureExtra> FeatureExtras { get; set; } = new();
}
```

### BillingPlanPriceFeatureExtra

```csharp
using Suite360.Core.Domain.Common;

namespace Suite360.Core.Domain.Entities;

public class BillingPlanPriceFeatureExtra : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanPriceId { get; set; }
    public BillingPlanPrice Price { get; set; }
    public Guid BillingFeatureId { get; set; }
    public BillingFeature Feature { get; set; }
    public decimal ExtraUnitAmount { get; set; }
}
```

### BillingPlanPriceGateway

```csharp
using Suite360.Core.Domain.Common;

namespace Suite360.Core.Domain.Entities;

public class BillingPlanPriceGateway : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanPriceId { get; set; }
    public BillingPlanPrice Price { get; set; }
    public Guid BillingGatewayId { get; set; }
    public BillingGateway Gateway { get; set; }

    public string ExternalProductId { get; set; }
    public string ExternalPriceId { get; set; }

    public GatewaySyncStatus SyncStatus { get; set; }
    public string SyncError { get; set; }
    public DateTime? LastSyncedAt { get; set; }
    public bool IsActive { get; set; } = true;
}
```

## Subscription copy

### SubscriptionStatus

```csharp
namespace Suite360.Core.Domain.Entities;

public enum SubscriptionStatus
{
    Pending = 0,
    Active = 1,
    PastDue = 2,
    Canceled = 3,
    Superseded = 4,
    OnTrial = 5,
}
```

`Pending` is assigned and not paid. It is not current and grants nothing. `OnTrial` is assigned when the plan has trial days. `Active` is the paid current subscription. A new assign inserts a new `TenantSubscription`. The old row stays as it was. The cash invoice rules are below.

### TenantSubscription

One row per assignment. The chosen price is stored here, including the extra seat amount.

```csharp
using Suite360.Core.Domain.Common;
using Suite360.Core.Domain.Constants;

namespace Suite360.Core.Domain.Entities;

public class TenantSubscription : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }

    public Guid BillingPlanId { get; set; }
    public Guid BillingPlanVersionId { get; set; }
    public Guid BillingPlanPriceId { get; set; }

    public string PlanCode { get; set; }
    public string PlanName { get; set; }

    public SeatBillingModel SeatBillingModel { get; set; }
    public int TrialDays { get; set; }

    public BillingInterval Interval { get; set; }
    public Currency Currency { get; set; }
    public decimal Amount { get; set; }
    public decimal? ExtraSeatAmount { get; set; }

    public SubscriptionStatus Status { get; set; }
    public bool IsCurrent { get; set; }
    public DateTime AssignedAt { get; set; }
    public Guid? AssignedByUserId { get; set; }
    public Guid? BillingGatewayId { get; set; }

    public DateTime? TrialEndsAt { get; set; }
    public DateTime? CurrentPeriodStart { get; set; }
    public DateTime? CurrentPeriodEnd { get; set; }
    public DateTime? ActivatedAt { get; set; }
    public DateTime? CanceledAt { get; set; }
    public string CancelReason { get; set; }
    public bool CancelAtPeriodEnd { get; set; }
    public DateTime? EndedAt { get; set; }

    public string ExternalCustomerId { get; set; }
    public string ExternalSubscriptionId { get; set; }
}
```

`ExtraSeatAmount` is the copied price for extra users. `AssignedByUserId` is the admin who created the organization. `BillingGatewayId` is the cash gateway when this invoice path is used.

`TrialEndsAt` is the create date plus the trial days. It stays empty when the plan has no trial. `CurrentPeriodStart` and `CurrentPeriodEnd` stay empty until an invoice is paid, then they copy that invoice period. `ActivatedAt` is set when the status becomes `Active`. Cancel fields and the external ids stay empty until cancellation or a card gateway is used.

## Cash invoice

The first invoice is the cash bill for one subscription period. Renewal, card checkout, and extra users, projects, and boards are later. This invoice is created only when the selected price includes the cash gateway.

A monthly period is 30 days. A yearly period is 365 days. `DueAt` is the last day the invoice can be paid. For a trial, `DueAt` is the period start plus `DueDays`, so the bill does not become overdue during the trial. `DueDays` is a setting.

- The plan has trial days. The subscription status is `OnTrial` and `TrialEndsAt` is set. The invoice is `Open`. The invoice period starts the day after `TrialEndsAt`.
- The plan has no trial days. The subscription status is `Pending` and `TrialEndsAt` is empty. The invoice is `Open`. The period starts the day after create.

The amount, currency, and interval are copied from the subscription. A later plan edit does not change this invoice.

A daily check moves an unpaid invoice:

- After `DueAt`, while the period is still open, the status becomes `Overdue`. It can still be paid. The subscription stays `Pending`.
- After `PeriodEnd`, if it was never fully paid, the status becomes `Expired`. The subscription stays `Pending`. The missed period is not billed again. Expiry does not create the next invoice.

`Voided` means the invoice was issued in error and is not collected. `Cancelled` means the bill was withdrawn before payment. `PartiallyPaid` is reserved. Nothing sets it yet. Later it means the payment rows are greater than zero and less than the invoice total. The full total sets the invoice to `Paid`, copies the period onto the subscription, sets `ActivatedAt`, and sets the subscription status to `Active`.

When the organization wants to use the product again after an expired invoice, a new `Open` invoice is created. Its period starts that day and lasts one interval. The amount is the amount stored on the subscription. The subscription stays `Pending` until that invoice is paid. The expired invoice stays as it was.

### InvoiceStatus

```csharp
public enum InvoiceStatus
{
    Open = 0,
    Paid = 1,
    PartiallyPaid = 2,
    Overdue = 3,
    Expired = 4,
    Voided = 5,
    Cancelled = 6,
}
```

### InvoicePaymentType

```csharp
public enum InvoicePaymentType
{
    Cash = 0,
}
```

### InvoiceLineType

The first invoice has one line, `Plan`. The later line types are on the table so a future invoice can list extras. They are not written now.

```csharp
public enum InvoiceLineType
{
    Plan = 0,
    ExtraUsers = 1,
    ExtraProjects = 2,
    ExtraBoards = 3,
}
```

### BillingInvoice

```csharp
public class BillingInvoice : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid TenantSubscriptionId { get; set; }

    public string Number { get; set; }
    public InvoiceStatus Status { get; set; }
    public Currency Currency { get; set; }
    public decimal Amount { get; set; }
    public BillingInterval Interval { get; set; }

    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public int DueDays { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime IssuedAt { get; set; }
    public DateTime? PaidAt { get; set; }

    public List<BillingInvoiceLine> Lines { get; set; } = new();
    public List<BillingInvoicePayment> Payments { get; set; } = new();
}
```

`Amount` is the total. For the first invoice it equals the single plan line.

### BillingInvoiceLine

One row per charge on the invoice. The plan line uses quantity 1 and the subscription amount. An extra line uses the quantity bought and the unit price copied at that time.

```csharp
public class BillingInvoiceLine : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingInvoiceId { get; set; }
    public BillingInvoice Invoice { get; set; }

    public InvoiceLineType LineType { get; set; }
    public string Description { get; set; }
    public int Quantity { get; set; }
    public decimal UnitAmount { get; set; }
    public decimal LineTotal { get; set; }
    public int SortOrder { get; set; }
}
```

| Line | When | Quantity | Unit amount | Line total |
|------|------|----------|-------------|------------|
| `Plan` | First cash invoice, and a new invoice after an expired one | 1 | Subscription `Amount` | Same as the unit amount |
| `ExtraUsers` | Later | Users bought | Subscription `ExtraSeatAmount` | Quantity × unit amount |
| `ExtraProjects` | Later | Projects bought | That price's project extra | Quantity × unit amount |
| `ExtraBoards` | Later | Boards bought | That price's board extra | Quantity × unit amount |

### InvoicePaymentStatus

```csharp
public enum InvoicePaymentStatus
{
    Pending = 0,
    Succeeded = 1,
    Failed = 2,
}
```

### BillingInvoicePayment

One row each time a payment is recorded against the invoice. No payment row is inserted when the invoice is created. A cash payment is saved as `Succeeded` by the admin who recorded it. `RecordedByUserId` is empty for a card payment. The gateway id is the seeded cash gateway. `ReceiptNumber`, `Notes`, and the attachment are the cash audit record.

`IdempotencyKey` is unique. `ExternalTransactionId` is unique per gateway. A repeated card webhook finds the existing row and does not insert another payment. Those card fields stay empty for cash.

```csharp
public class BillingInvoicePayment : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid BillingInvoiceId { get; set; }
    public BillingInvoice Invoice { get; set; }
    public Guid BillingGatewayId { get; set; }
    public Guid? RecordedByUserId { get; set; }

    public InvoicePaymentType PaymentType { get; set; }
    public InvoicePaymentStatus Status { get; set; }
    public decimal Amount { get; set; }
    public Currency Currency { get; set; }
    public DateTime PaidAt { get; set; }

    public string ReceiptNumber { get; set; }
    public string Notes { get; set; }
    public string AttachmentName { get; set; }
    public string AttachmentUrl { get; set; }

    public string ExternalTransactionId { get; set; }
    public string IdempotencyKey { get; set; }
}
```
