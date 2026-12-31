using System.Text.Json;
using Seasbroker.Infrastructure.Persistence.Entities;

namespace Seasbroker.Modules.Charter.Application;

// ASP.NET serializes these as camelCase by default.

public class CharterVesselDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ImoNumber { get; set; }
    /// <summary>9-digit AIS identity used for live tracking.</summary>
    public string? Mmsi { get; set; }
    /// <summary>Last live AIS position, or null when the vessel has no MMSI or hasn't been seen yet.</summary>
    public VesselPositionDto? Position { get; set; }
    public string VesselType { get; set; } = string.Empty;
    /// <summary>Capacity in tonnes (stored as Vessel.Dwt).</summary>
    public double Capacity { get; set; }
    public string? OperatingArea { get; set; }
    public decimal? DailyRate { get; set; }
    public decimal? MobilizationCost { get; set; }
    public decimal? DemobilizationCost { get; set; }
    public string Currency { get; set; } = string.Empty;
    /// <summary>Owner-set status: Available, Busy, UnderMaintenance or Inactive.</summary>
    public string Status { get; set; } = string.Empty;
    /// <summary>Status for the requested date range (Available/Busy/UnderMaintenance/Inactive); equals Status when no range was given.</summary>
    public string AvailabilityStatus { get; set; } = string.Empty;
    public string ApprovalStatus { get; set; } = string.Empty;
    public Guid? CompanyId { get; set; }
    public string? CompanyName { get; set; }
    public string? FlagCountry { get; set; }
    public string? Notes { get; set; }
    public string? CurrentPort { get; set; }
    public int? YearBuilt { get; set; }
    public string? ClassSociety { get; set; }
    public int? CrewCount { get; set; }
    /// <summary>Type-specific technical data (keys from the config's specFields).</summary>
    public IReadOnlyDictionary<string, JsonElement> Specs { get; set; } = new Dictionary<string, JsonElement>();
    public IReadOnlyList<VesselDocumentDto> Documents { get; set; } = Array.Empty<VesselDocumentDto>();
    /// <summary>Upcoming/ongoing booked periods, so a booked vessel never just reads "Available".</summary>
    public IReadOnlyList<AvailabilityWindowDto> BookedPeriods { get; set; } = Array.Empty<AvailabilityWindowDto>();
    /// <summary>Approval state of the owning company; a vessel can't be published before it is Approved.</summary>
    public string? CompanyApprovalStatus { get; set; }
    public IReadOnlyList<string> ImageUrls { get; set; } = Array.Empty<string>();
    public DateTime Created { get; set; }
}

public class VesselPositionDto
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double? SpeedKnots { get; set; }
    public double? CourseDegrees { get; set; }
    /// <summary>UTC time of the AIS report.</summary>
    public DateTime At { get; set; }
    public string? NearestPort { get; set; }
    public string? NearestPortCountry { get; set; }
    public double? NearestPortKm { get; set; }
}

public class VesselDocumentDto
{
    public Guid Id { get; set; }
    public string DocType { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public DateTime ExpiresOn { get; set; }
    public bool Expired { get; set; }
    /// <summary>Expires within the next month (the owner is reminded at this point).</summary>
    public bool ExpiringSoon { get; set; }
}

public class SaveVesselRequest
{
    public string? Name { get; set; }
    public string? ImoNumber { get; set; }
    /// <summary>9-digit AIS identity; an empty string clears it.</summary>
    public string? Mmsi { get; set; }
    public string? VesselType { get; set; }
    public double? Capacity { get; set; }
    public string? OperatingArea { get; set; }
    public decimal? DailyRate { get; set; }
    public decimal? MobilizationCost { get; set; }
    public decimal? DemobilizationCost { get; set; }
    /// <summary>Available, Busy, UnderMaintenance or Inactive.</summary>
    public string? Status { get; set; }
    public string? FlagCountry { get; set; }
    public string? Notes { get; set; }
    public string? CurrentPort { get; set; }
    public int? YearBuilt { get; set; }
    public string? ClassSociety { get; set; }
    public int? CrewCount { get; set; }
    /// <summary>Technical specs for the vessel type; replaces the stored set when sent.</summary>
    public Dictionary<string, JsonElement>? Specs { get; set; }
}

public class AvailabilityWindowDto
{
    public Guid Id { get; set; }
    public DateTime From { get; set; }
    public DateTime To { get; set; }
}

public class SaveAvailabilityRequest
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
}

public class CreateCharterRequestRequest
{
    public string? Area { get; set; }
    public string? VesselType { get; set; }
    public int DurationDays { get; set; }
    public double RequiredCapacity { get; set; }
    public DateTime StartDate { get; set; }
    public string? AdditionalRequirements { get; set; }
    /// <summary>When true the request is submitted and matched immediately; otherwise it is saved as a Draft.</summary>
    public bool Submit { get; set; }
}

public class CharterRequestDto
{
    public Guid Id { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public Guid ClientUserId { get; set; }
    public string? ClientName { get; set; }
    public string? ClientEmail { get; set; }
    public ClientProfileDto? Client { get; set; }
    public string Area { get; set; } = string.Empty;
    public string VesselType { get; set; } = string.Empty;
    public int DurationDays { get; set; }
    public double RequiredCapacity { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string? AdditionalRequirements { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? SubmittedAt { get; set; }
    public DateTime? MatchedAt { get; set; }
    public DateTime Created { get; set; }
    public int QuotationCount { get; set; }
    public IReadOnlyList<CharterMatchDto>? Matches { get; set; }
}

/// <summary>Who the owner is quoting.</summary>
public class ClientProfileDto
{
    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? CompanyName { get; set; }
    public string? Phone { get; set; }
    public string? Country { get; set; }
    public string? ProjectField { get; set; }
    public string? JobRole { get; set; }
}

public class CharterMessageDto
{
    public Guid Id { get; set; }
    public Guid QuotationId { get; set; }
    public Guid SenderUserId { get; set; }
    public string? SenderName { get; set; }
    public bool Mine { get; set; }
    public string Body { get; set; } = string.Empty;
    public DateTime Created { get; set; }
}

public class SendMessageRequest
{
    public string? Body { get; set; }
}

public class CharterMatchDto
{
    public Guid Id { get; set; }
    public Guid CharterRequestId { get; set; }
    public string? RequestReference { get; set; }
    public int Rank { get; set; }
    /// <summary>"Best Match" for rank 1, otherwise "Alternative".</summary>
    public string Label { get; set; } = string.Empty;
    public decimal Score { get; set; }
    public string Explanation { get; set; } = string.Empty;
    public IReadOnlyDictionary<string, decimal> Breakdown { get; set; } = new Dictionary<string, decimal>();
    public CharterVesselDto? Vessel { get; set; }
    public CostBreakdownDto Costs { get; set; } = new();
}

public class CostBreakdownDto
{
    public decimal DailyRate { get; set; }
    public int DurationDays { get; set; }
    public decimal TotalRentalCost { get; set; }
    public decimal MobilizationCost { get; set; }
    public decimal DemobilizationCost { get; set; }
    public decimal EstimatedTotalCost { get; set; }
    public string Currency { get; set; } = string.Empty;
}

public class FindMatchesRequest
{
    public string? Area { get; set; }
    public string? VesselType { get; set; }
    public int DurationDays { get; set; }
    public double RequiredCapacity { get; set; }
    public DateTime StartDate { get; set; }
}

public class RequestQuotationRequest
{
    public Guid MatchResultId { get; set; }
}

/// <summary>What the client is willing to pay, in the same parts as the quotation.</summary>
public class CounterOfferRequest
{
    public decimal DailyRate { get; set; }
    public decimal MobilizationCost { get; set; }
    public decimal DemobilizationCost { get; set; }
    public string? Notes { get; set; }
}

public class CounterOfferDto
{
    public CostBreakdownDto Costs { get; set; } = new();
    public string? Notes { get; set; }
    public DateTime At { get; set; }
    /// <summary>True until the company answers it.</summary>
    public bool Pending { get; set; }
}

public class SubmitQuotationRequest
{
    public decimal DailyRate { get; set; }
    public decimal MobilizationCost { get; set; }
    public decimal DemobilizationCost { get; set; }
    /// <summary>Quotation validity in days from now; defaults to the configured value.</summary>
    public int? ValidityDays { get; set; }
    public string? Notes { get; set; }
}

public class ReasonRequest
{
    public string? Reason { get; set; }
}

public class CharterQuotationDto
{
    public Guid Id { get; set; }
    public Guid CharterRequestId { get; set; }
    public string RequestReference { get; set; } = string.Empty;
    public string? ClientName { get; set; }
    public ClientProfileDto? Client { get; set; }
    public string Area { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public double RequiredCapacity { get; set; }
    public string? AdditionalRequirements { get; set; }
    public string Status { get; set; } = string.Empty;
    public CharterVesselDto? Vessel { get; set; }
    public Guid CompanyId { get; set; }
    public string? CompanyName { get; set; }
    public CostBreakdownDto Costs { get; set; } = new();
    public CounterOfferDto? CounterOffer { get; set; }
    public DateTime? ValidUntil { get; set; }
    public bool IsExpired { get; set; }
    public string? Notes { get; set; }
    public decimal? MatchScore { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateTime? RespondedAt { get; set; }
    public DateTime Created { get; set; }
}

public class CharterBookingDto
{
    public Guid Id { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public Guid CharterRequestId { get; set; }
    public string RequestReference { get; set; } = string.Empty;
    public Guid QuotationId { get; set; }
    public CharterVesselDto? Vessel { get; set; }
    public Guid CompanyId { get; set; }
    public string? CompanyName { get; set; }
    public Guid ClientUserId { get; set; }
    public string? ClientName { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public decimal EstimatedTotalCost { get; set; }
    public string Currency { get; set; } = string.Empty;
    public CostBreakdownDto? Costs { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }
    public decimal? CancellationFee { get; set; }
    public DateTime Created { get; set; }
}

public class CompanyDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Country { get; set; }
    public string? Description { get; set; }
    public string ApprovalStatus { get; set; } = string.Empty;
    public string? RejectionReason { get; set; }
    public int VesselCount { get; set; }
    public DateTime Created { get; set; }
}

public class UpdateCompanyRequest
{
    public string? Name { get; set; }
    public string? Phone { get; set; }
    public string? Country { get; set; }
    public string? Description { get; set; }
}

public class CharterConfigDto
{
    public string Currency { get; set; } = string.Empty;
    public IReadOnlyList<AreaDefinition> Areas { get; set; } = Array.Empty<AreaDefinition>();
    public IReadOnlyList<string> VesselTypes { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> VesselStatuses { get; set; } = Array.Empty<string>();
    /// <summary>Vessel type -> its technical fields; drives the owner form and the marketplace filters.</summary>
    public IReadOnlyDictionary<string, SpecField[]> SpecFields { get; set; } = new Dictionary<string, SpecField[]>();
    public IReadOnlyList<string> DocumentTypes { get; set; } = Array.Empty<string>();
    public CancellationRules CancellationRules { get; set; } = new(0, 0);
}

public class CharterStatsDto
{
    public int TotalVessels { get; set; }
    public int AvailableVessels { get; set; }
    public int BusyVessels { get; set; }
    public int UnderMaintenanceVessels { get; set; }
    public int InactiveVessels { get; set; }
    public int PendingVesselApprovals { get; set; }
    public int PendingCompanyApprovals { get; set; }
    public int ActiveRequests { get; set; }
    public int PendingQuotations { get; set; }
    public int ConfirmedBookings { get; set; }
    public int CompletedCharters { get; set; }
    public decimal TotalBookedValue { get; set; }
    public string Currency { get; set; } = string.Empty;
    public IReadOnlyDictionary<string, int> RequestsByStatus { get; set; } = new Dictionary<string, int>();
    public IReadOnlyDictionary<string, int> BookingsByStatus { get; set; } = new Dictionary<string, int>();
}

public static class VesselStatusLabels
{
    public const string Available = "Available";
    public const string Busy = "Busy";
    public const string UnderMaintenance = "UnderMaintenance";
    public const string Inactive = "Inactive";

    public static readonly string[] All = [Available, Busy, UnderMaintenance, Inactive];

    /// <summary>Stored status -> label shown to users ("Active" is displayed as "Available").</summary>
    public static string ToLabel(string stored) => stored switch
    {
        VesselStatus.Active => Available,
        VesselStatus.Busy => Busy,
        VesselStatus.Maintenance => UnderMaintenance,
        _ => Inactive,
    };

    public static string? ToStored(string? label) => label switch
    {
        Available => VesselStatus.Active,
        Busy => VesselStatus.Busy,
        UnderMaintenance => VesselStatus.Maintenance,
        Inactive => VesselStatus.Inactive,
        _ => null,
    };
}
