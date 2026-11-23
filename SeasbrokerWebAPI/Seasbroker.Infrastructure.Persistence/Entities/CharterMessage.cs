namespace Seasbroker.Infrastructure.Persistence.Entities;

/// <summary>A chat message between the client and the vessel owner, scoped to one quotation.</summary>
public class CharterMessage : AuditableEntity
{
    public Guid QuotationId { get; set; }

    public Guid SenderUserId { get; set; }

    public string Body { get; set; } = string.Empty;
}
