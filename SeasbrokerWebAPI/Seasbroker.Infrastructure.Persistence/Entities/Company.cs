namespace Seasbroker.Infrastructure.Persistence.Entities;

/// <summary>A vessel-owning company. One owner user per company.</summary>
public class Company : AuditableEntity
{
    public string Name { get; set; } = string.Empty;

    public Guid OwnerUserId { get; set; }

    public string ContactEmail { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public string? Country { get; set; }

    public string? Description { get; set; }

    public string ApprovalStatus { get; set; } = ApprovalState.Pending;

    public string? RejectionReason { get; set; }
}
