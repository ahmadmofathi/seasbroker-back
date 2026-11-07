namespace Seasbroker.Infrastructure.Persistence.Entities;

public class CharterBooking : AuditableEntity
{
    public string ReferenceNumber { get; set; } = string.Empty;

    public Guid CharterRequestId { get; set; }

    public CharterRequest CharterRequest { get; set; } = null!;

    public Guid QuotationId { get; set; }

    public CharterQuotation Quotation { get; set; } = null!;

    public Guid VesselId { get; set; }

    public Vessel Vessel { get; set; } = null!;

    public Guid CompanyId { get; set; }

    public Guid ClientUserId { get; set; }

    public DateTime StartDate { get; set; }

    /// <summary>Exclusive end.</summary>
    public DateTime EndDate { get; set; }

    public string Status { get; set; } = CharterBookingStatus.PendingConfirmation;

    public decimal EstimatedTotalCost { get; set; }

    public string Currency { get; set; } = string.Empty;

    public DateTime? CancelledAt { get; set; }

    public Guid? CancelledBy { get; set; }

    public string? CancellationReason { get; set; }

    public decimal? CancellationFee { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
