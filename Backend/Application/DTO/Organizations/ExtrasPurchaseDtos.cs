using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.DTO;

/// <summary>What the Buy extras dialog shows. When BlockedMessage is set nothing can be bought, and it says why.</summary>
public sealed class ExtrasOptionsDto
{
    public string? BlockedMessage { get; set; }
    public Guid? OpenInvoiceId { get; set; }
    public string? OpenInvoiceNumber { get; set; }
    public Currency? Currency { get; set; }
    public DateOnly? PeriodStart { get; set; }
    public DateOnly? PeriodLastDay { get; set; }
    public int DaysLeft { get; set; }
    public int PeriodDays { get; set; }
    /// <summary>False when Company Suits was asked for its usage and did not answer.</summary>
    public bool UsageAvailable { get; set; } = true;
    public List<ExtrasOptionFeatureDto> Features { get; set; } = [];
}

public sealed class ExtrasOptionFeatureDto
{
    public Guid ApplicationFeatureId { get; set; }
    public string ApplicationName { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public int Included { get; set; }
    /// <summary>Extras already held for this period, paid or waiting for payment.</summary>
    public int Held { get; set; }
    public int MoreAllowed { get; set; }
    public int Step { get; set; }
    /// <summary>The price of one pack of Step units for a whole period.</summary>
    public decimal FullPackAmount { get; set; }
    /// <summary>One pack for the days left, as the invoice will charge it.</summary>
    public decimal PackAmount { get; set; }
    public int? Usage { get; set; }
}

public sealed class BuyExtrasRequest
{
    public List<OrganizationExtraRequest> Extras { get; set; } = [];
}

public sealed class BuyExtrasResultDto
{
    public Guid InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public Currency Currency { get; set; }
    public decimal Total { get; set; }
    public DateOnly DueOn { get; set; }
}
