namespace Seasbroker.Infrastructure.Persistence.Entities;

public class VesselImage : AuditableEntity
{
    public Guid VesselId { get; set; }

    public Vessel Vessel { get; set; } = null!;

    /// <summary>Storage key returned by IFileStorageService.</summary>
    public string StorageKey { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public int SortOrder { get; set; }
}
