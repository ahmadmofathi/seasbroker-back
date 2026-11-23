namespace Seasbroker.Infrastructure.Persistence.Entities;

public static class ApprovalState
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
}

public static class CharterVesselTypes
{
    public const string SupplyBoat = "Supply Boat";
    public const string Tugboat = "Tugboat";
    public const string CrewBoat = "Crew Boat";
    public const string AccommodationBarge = "Accommodation Barge";
    public const string FlatTopBarge = "Flat-top Barge";
    public const string JackUp = "Jack-up / Liftboat";
    public const string Ahts = "AHT / AHTS";
    public const string Multicat = "Multicat";
    public const string CraneBarge = "Crane Barge";
    public const string Dsv = "Dive Support Vessel";
    public const string BunkerBarge = "Bunker Barge";
    public const string Any = "Any";

    public static readonly string[] Concrete =
        [SupplyBoat, Tugboat, CrewBoat, AccommodationBarge, FlatTopBarge, JackUp, Ahts, Multicat, CraneBarge, Dsv, BunkerBarge];
}

public static class CharterRequestStatus
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string UnderReview = "UnderReview";
    public const string Matched = "Matched";
    /// <summary>Client asked an owner for a quotation; the owner has not replied yet.</summary>
    public const string QuotationRequested = "QuotationRequested";
    /// <summary>The owner has actually replied with a quotation.</summary>
    public const string QuotationSent = "QuotationSent";
    public const string Accepted = "Accepted";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";
    public const string Completed = "Completed";

    /// <summary>Statuses in which quotations can still be requested, answered or accepted.</summary>
    public static readonly string[] Open = [Matched, QuotationRequested, QuotationSent];

    public static readonly string[] Terminal = [Accepted, Rejected, Cancelled, Completed];
}

public static class CharterQuotationStatus
{
    /// <summary>Client asked the company for a quotation; company has not answered yet.</summary>
    public const string Requested = "Requested";
    public const string Submitted = "Submitted";
    public const string Accepted = "Accepted";
    /// <summary>Client rejected a submitted quotation.</summary>
    public const string Rejected = "Rejected";
    /// <summary>Company declined to quote.</summary>
    public const string Declined = "Declined";
    public const string Expired = "Expired";
    /// <summary>Superseded because another quotation was accepted or the request was cancelled.</summary>
    public const string Withdrawn = "Withdrawn";

    public static readonly string[] Open = [Requested, Submitted];
}

public static class CharterBookingStatus
{
    public const string PendingConfirmation = "PendingConfirmation";
    public const string Confirmed = "Confirmed";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    /// <summary>Statuses that hold the vessel for the booked dates.</summary>
    public static readonly string[] Blocking = [PendingConfirmation, Confirmed, InProgress];
}
