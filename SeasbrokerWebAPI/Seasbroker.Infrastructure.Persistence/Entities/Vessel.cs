namespace Seasbroker.Infrastructure.Persistence.Entities;

public class Vessel : AuditableEntity
{
    public string Name { get; set; } = string.Empty;

    public string? ImoNumber { get; set; }

    /// <summary>9-digit AIS identity; when set, the vessel's live position is tracked through AISstream.</summary>
    public string? Mmsi { get; set; }

    /// <summary>Last AIS position report (WGS84). Null until the vessel has been seen.</summary>
    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    /// <summary>Speed over ground in knots, from the last AIS report.</summary>
    public double? SpeedKnots { get; set; }

    /// <summary>Course over ground in degrees, from the last AIS report.</summary>
    public double? CourseDegrees { get; set; }

    /// <summary>UTC time of the last AIS position report.</summary>
    public DateTime? PositionAt { get; set; }

    public string VesselType { get; set; } = string.Empty;

    public double Dwt { get; set; }

    public int? TeuCapacity { get; set; }

    public double? LengthOverall { get; set; }

    public double? Beam { get; set; }

    public double? Draft { get; set; }

    public string CurrentPort { get; set; } = string.Empty;

    public string? FlagCountry { get; set; }

    public string Status { get; set; } = VesselStatus.Active;

    public Guid? CustomerId { get; set; }

    public Customer? Customer { get; set; }

    /// <summary>The Ship Brokerage request this vessel was added to the fleet from, if any.</summary>
    public Guid? RequestedQuoteId { get; set; }

    public RequestedQuote? RequestedQuote { get; set; }

    public string? Notes { get; set; }

    /// <summary>
    /// A container ship with reefer plugs can carry refrigerated cargo. False unless someone says
    /// otherwise, so refrigerated cargo is never proposed for a vessel that might not have them.
    /// </summary>
    public bool ReeferPlugs { get; set; }

    /// <summary>Owning company when the vessel is offered for charter; null for brokerage/cargo fleet vessels.</summary>
    public Guid? CompanyId { get; set; }

    public string? OperatingArea { get; set; }

    public int? YearBuilt { get; set; }

    public string? ClassSociety { get; set; }

    public int? CrewCount { get; set; }

    /// <summary>Type-specific technical specifications as a JSON object (key -> value); keys come from CharterSpecs.</summary>
    public string? SpecsJson { get; set; }

    public decimal? DailyRate { get; set; }

    public decimal? MobilizationCost { get; set; }

    public decimal? DemobilizationCost { get; set; }

    /// <summary>Admin approval for the charter marketplace. Pre-existing vessels default to Approved.</summary>
    public string ApprovalStatus { get; set; } = ApprovalState.Approved;

    public ICollection<VesselImage> Images { get; set; } = new List<VesselImage>();

    public ICollection<VesselAvailability> Availabilities { get; set; } = new List<VesselAvailability>();
}
