namespace Billing.Application.DTO;

/// <summary>Whether a plan can be published: problems block it, warnings don't. Each names the step to fix.</summary>
public sealed class PlanPublishCheckDto
{
    public bool CanPublish { get; set; }
    public List<PlanPublishIssueDto> Problems { get; set; } = [];
    public List<PlanPublishIssueDto> Warnings { get; set; } = [];

    public DateTime? PublishScheduledAt { get; set; }
    public string? PublishScheduledByName { get; set; }
    public string? PublishFailedReason { get; set; }
}

public sealed class PlanPublishIssueDto
{
    // Basics, Applications or Prices: the stepper step that fixes it.
    public string Step { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

public sealed class PublishPlanRequest
{
    public uint? RowVersion { get; set; }
}

public sealed class SchedulePlanPublishRequest
{
    // UTC. In the future and at most a year ahead.
    public DateTime PublishAt { get; set; }
    public uint? RowVersion { get; set; }
}

public sealed record AdminContactDto(string Email, string FirstName, string FullName);

/// <summary>What switching the plan off would do, for the confirmation before it. Nothing is changed.</summary>
public sealed class PlanSwitchOffImpactDto
{
    // Trials ended: the First invoice Cancelled and the subscription Cancelled; the organization can trial again.
    public int TrialsEnded { get; set; }

    // Subscriptions with an unpaid plan invoice: both the invoice and the subscription Cancelled.
    public int SubscriptionsCancelled { get; set; }
    public int PlanInvoicesCancelled { get; set; }

    // Unpaid Extras invoices Cancelled; nothing they bought is granted.
    public int ExtrasInvoicesCancelled { get; set; }

    // Paid subscriptions that run to their cycle end and won't renew.
    public int SubscriptionsNotRenewing { get; set; }
    public int PaymentsFailed { get; set; }
}

public sealed class SwitchPlanOffRequest
{
    public string Reason { get; set; } = string.Empty;
    public uint? RowVersion { get; set; }
}
