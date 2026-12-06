namespace Billing.Application.DTO;

/// <summary>Whether an email already belongs to any user. It never says which user.</summary>
public sealed class EmailTakenDto
{
    public bool Taken { get; set; }
}
