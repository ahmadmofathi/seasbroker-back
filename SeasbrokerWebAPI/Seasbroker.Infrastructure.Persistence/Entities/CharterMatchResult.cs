namespace Seasbroker.Infrastructure.Persistence.Entities;

/// <summary>Snapshot of one ranked recommendation shown to the client.</summary>
public class CharterMatchResult : AuditableEntity
{
    public Guid CharterRequestId { get; set; }

    public CharterRequest CharterRequest { get; set; } = null!;

    public Guid VesselId { get; set; }

    public Vessel Vessel { get; set; } = null!;

    public Guid CompanyId { get; set; }

    /// <summary>1 = best match.</summary>
    public int Rank { get; set; }

    public decimal Score { get; set; }

    public string Explanation { get; set; } = string.Empty;

    public string? ScoreBreakdown { get; set; }

    public decimal DailyRate { get; set; }

    public int DurationDays { get; set; }

    public decimal TotalRentalCost { get; set; }

    public decimal MobilizationCost { get; set; }

    public decimal DemobilizationCost { get; set; }

    public decimal EstimatedTotalCost { get; set; }

    public string Currency { get; set; } = string.Empty;
}
