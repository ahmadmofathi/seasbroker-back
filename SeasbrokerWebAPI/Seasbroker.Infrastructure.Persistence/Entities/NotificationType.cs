namespace Seasbroker.Infrastructure.Persistence.Entities;

public static class NotificationType
{
    public const string MatchPendingApproval = "MatchPendingApproval";

    public const string MatchApproved = "MatchApproved";

    public const string MatchRejected = "MatchRejected";

    public const string MatchCancelled = "MatchCancelled";

    public const string MatchCompleted = "MatchCompleted";

    public const string CharterRequestSubmitted = "CharterRequestSubmitted";

    public const string CharterMatchFound = "CharterMatchFound";

    public const string CharterQuotationRequested = "CharterQuotationRequested";
    public const string CharterCounterOffer = "CharterCounterOffer";

    public const string CharterQuotationSubmitted = "CharterQuotationSubmitted";

    public const string CharterQuotationAccepted = "CharterQuotationAccepted";

    public const string CharterQuotationRejected = "CharterQuotationRejected";

    public const string CharterBookingConfirmed = "CharterBookingConfirmed";

    public const string CharterBookingCancelled = "CharterBookingCancelled";

    public const string CharterQuotationDeclined = "CharterQuotationDeclined";

    public const string CharterBookingStarted = "CharterBookingStarted";

    public const string CharterBookingCompleted = "CharterBookingCompleted";

    public const string CharterRequestUpdated = "CharterRequestUpdated";

    public const string CharterApprovalChanged = "CharterApprovalChanged";

    public const string CharterChatMessage = "CharterChatMessage";

    public const string CharterDocumentExpiring = "CharterDocumentExpiring";

    public const string NewChatMessage = "NewChatMessage";

    public const string SystemNotification = "SystemNotification";
}
