namespace Seasbroker.Infrastructure.Persistence.Entities;

public class CharterRequest : AuditableEntity
{
    public string ReferenceNumber { get; set; } = string.Empty;

    public Guid ClientUserId { get; set; }

    public string Area { get; set; } = string.Empty;

    /// <summary>"Supply Boat", "Tugboat" or "Any".</summary>
    public string VesselType { get; set; } = CharterVesselTypes.Any;

    public int DurationDays { get; set; }

    /// <summary>Required capacity in tonnes (compared against Vessel.Dwt).</summary>
    public double RequiredCapacity { get; set; }

    public DateTime StartDate { get; set; }

    public string? AdditionalRequirements { get; set; }

    public string Status { get; set; } = CharterRequestStatus.Draft;

    public DateTime? SubmittedAt { get; set; }

    public DateTime? MatchedAt { get; set; }

    /// <summary>Exclusive end of the charter period.</summary>
    public DateTime EndDate => StartDate.AddDays(DurationDays);

    public ICollection<CharterMatchResult> MatchResults { get; set; } = new List<CharterMatchResult>();
}
