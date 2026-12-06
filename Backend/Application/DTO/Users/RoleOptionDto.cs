namespace Billing.Application.DTO;

/// <summary>A role an admin user can be given, as the role picker shows it.</summary>
public sealed class RoleOptionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    /// <summary>A super role has every permission; only a super admin can give it.</summary>
    public bool IsSuper { get; set; }
}
