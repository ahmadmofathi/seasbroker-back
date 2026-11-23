namespace Seasbroker.Infrastructure.Persistence.Entities;

/// <summary>A PDF certificate or insurance document for a vessel; the owner is reminded a month before ExpiresOn.</summary>
public class VesselDocument : AuditableEntity
{
    public Guid VesselId { get; set; }

    public Vessel Vessel { get; set; } = null!;

    /// <summary>One of CharterDocumentTypes.</summary>
    public string DocType { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public string StorageKey { get; set; } = string.Empty;

    public DateTime ExpiresOn { get; set; }

    /// <summary>Set once the one-month reminder has gone out, so it is sent a single time.</summary>
    public DateTime? ReminderSentAt { get; set; }
}

public static class CharterDocumentTypes
{
    public static readonly string[] All =
        ["Class Certificate", "P&I Insurance", "H&M Insurance", "ISM Certificate", "ISPS Certificate", "Safety Certificate"];
}
