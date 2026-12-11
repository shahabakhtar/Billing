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
    public uint? Version { get; set; }
}

public sealed class SchedulePlanPublishRequest
{
    // UTC. In the future and at most a year ahead.
    public DateTime PublishAt { get; set; }
    public uint? Version { get; set; }
}

public sealed record AdminContactDto(string Email, string FirstName, string FullName);
