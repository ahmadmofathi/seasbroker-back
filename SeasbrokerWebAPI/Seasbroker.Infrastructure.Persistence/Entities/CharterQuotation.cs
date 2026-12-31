namespace Seasbroker.Infrastructure.Persistence.Entities;

public class CharterQuotation : AuditableEntity
{
    public Guid CharterRequestId { get; set; }

    public CharterRequest CharterRequest { get; set; } = null!;

    public Guid VesselId { get; set; }

    public Vessel Vessel { get; set; } = null!;

    public Guid CompanyId { get; set; }

    public Guid? MatchResultId { get; set; }

    public string Status { get; set; } = CharterQuotationStatus.Requested;

    public decimal DailyRate { get; set; }

    public int DurationDays { get; set; }

    public decimal TotalRentalCost { get; set; }

    public decimal MobilizationCost { get; set; }

    public decimal DemobilizationCost { get; set; }

    public decimal EstimatedTotalCost { get; set; }

    public string Currency { get; set; } = string.Empty;

    public DateTime? ValidUntil { get; set; }

    public string? Notes { get; set; }

    /// <summary>
    /// The client's latest counter-offer. While the status is Requested it waits for the company; after the
    /// company quotes again it stays as a record of what the client asked for.
    /// </summary>
    public decimal? CounterDailyRate { get; set; }

    public decimal? CounterMobilizationCost { get; set; }

    public decimal? CounterDemobilizationCost { get; set; }

    public decimal? CounterTotalCost { get; set; }

    public string? CounterNotes { get; set; }

    public DateTime? CounteredAt { get; set; }

    public DateTime? SubmittedAt { get; set; }

    public DateTime? RespondedAt { get; set; }
}
