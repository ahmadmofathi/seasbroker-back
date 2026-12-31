using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Seasbroker.Infrastructure.Persistence;
using Seasbroker.Infrastructure.Persistence.Entities;
using Seasbroker.Modules.Notifications.Application.Queries;
using Seasbroker.Modules.Notifications.Application.Services;

namespace Seasbroker.Modules.Charter.Application;

public interface ICharterNotifier
{
    Task RequestSubmittedAsync(CharterRequest request, CancellationToken ct);
    Task MatchFoundAsync(CharterRequest request, IReadOnlyCollection<CharterMatchResult> matches, CancellationToken ct);
    Task QuotationRequestedAsync(CharterQuotation quotation, CharterRequest request, CancellationToken ct);
    Task QuotationSubmittedAsync(CharterQuotation quotation, CharterRequest request, CancellationToken ct);
    Task QuotationDecisionAsync(CharterQuotation quotation, CharterRequest request, bool accepted, CancellationToken ct);
    Task BookingConfirmedAsync(CharterBooking booking, CancellationToken ct);
    Task BookingCancelledAsync(CharterBooking booking, Guid cancelledBy, CancellationToken ct);
    Task QuotationDeclinedAsync(CharterQuotation quotation, CharterRequest request, CancellationToken ct);
    Task BookingProgressAsync(CharterBooking booking, bool completed, Guid actorId, CancellationToken ct);
    Task RequestStatusChangedAsync(CharterRequest request, CancellationToken ct);
    Task CompanyReviewedAsync(Company company, CancellationToken ct);
    Task VesselReviewedAsync(Vessel vessel, CancellationToken ct);
    Task VesselEditedAsync(Vessel vessel, CancellationToken ct);
    Task CounterOfferAsync(CharterQuotation quotation, CharterRequest request, CancellationToken ct);
    Task ChatMessageAsync(CharterMessage message, CharterRequest request, Guid recipient, CancellationToken ct);
    Task DocumentExpiringAsync(VesselDocument document, Vessel vessel, Guid ownerUserId, CancellationToken ct);
}

/// <summary>
/// Sends charter notifications through the shared dispatcher. Every notification carries an
/// event key (e.g. "quotation-submitted:{id}") and a repeat of the same key to the same user is skipped.
/// Failures never break the business operation that triggered them.
/// </summary>
public class CharterNotifier : ICharterNotifier
{
    private readonly SeasbrokerDbContext _db;
    private readonly INotificationDispatcher _dispatcher;
    private readonly INotificationRecipientResolver _recipients;
    private readonly ILogger<CharterNotifier> _logger;
    private readonly ICharterEmailSender _email;

    public CharterNotifier(
        SeasbrokerDbContext db,
        INotificationDispatcher dispatcher,
        INotificationRecipientResolver recipients,
        ILogger<CharterNotifier> logger,
        ICharterEmailSender email)
    {
        _email = email;
        _db = db;
        _dispatcher = dispatcher;
        _recipients = recipients;
        _logger = logger;
    }

    public async Task RequestSubmittedAsync(CharterRequest r, CancellationToken ct)
    {
        var admins = await _recipients.ResolveSuperuserIdsAsync(ct);
        await SendAsync(admins, $"request-submitted:{r.Id}", NotificationType.CharterRequestSubmitted,
            "New charter request", $"Request {r.ReferenceNumber}: {r.VesselType} in {r.Area}, {r.DurationDays} days from {r.StartDate:yyyy-MM-dd}.",
            new { requestId = r.Id }, ct);
    }

    public async Task MatchFoundAsync(CharterRequest r, IReadOnlyCollection<CharterMatchResult> matches, CancellationToken ct)
    {
        if (matches.Count == 0) return;

        await SendAsync([r.ClientUserId], $"match-found:{r.Id}:{matches.Count}", NotificationType.CharterMatchFound,
            "Vessels matched", $"{matches.Count} matching vessel(s) found for request {r.ReferenceNumber}.",
            new { requestId = r.Id }, ct);

        // Heads-up to the companies whose vessels were recommended.
        var owners = await _db.Companies.AsNoTracking()
            .Where(c => matches.Select(m => m.CompanyId).Contains(c.Id)).Select(c => c.OwnerUserId).ToListAsync(ct);
        await SendAsync(owners, $"match-company:{r.Id}", NotificationType.CharterMatchFound,
            "Your vessel was matched", $"One of your vessels was recommended for charter request {r.ReferenceNumber}.",
            new { requestId = r.Id }, ct);
    }

    public async Task QuotationRequestedAsync(CharterQuotation q, CharterRequest r, CancellationToken ct) =>
        await SendAsync(await CompanyOwnerAsync(q.CompanyId, ct), $"quotation-requested:{q.Id}",
            NotificationType.CharterQuotationRequested, "Quotation requested",
            $"A client requested a quotation for request {r.ReferenceNumber}.", new { requestId = r.Id, quotationId = q.Id }, ct);

    /// <summary>The client's price goes to the vessel owner and to the administrators.</summary>
    public async Task CounterOfferAsync(CharterQuotation q, CharterRequest r, CancellationToken ct) =>
        await SendAsync((await CompanyOwnerAsync(q.CompanyId, ct)).Concat(await _recipients.ResolveSuperuserIdsAsync(ct)),
            $"counter-offer:{q.Id}:{q.CounteredAt:O}", NotificationType.CharterCounterOffer, "Counter-offer received",
            $"The client offered {q.CounterTotalCost:0.00} {q.Currency} on request {r.ReferenceNumber}. The quotation was {q.EstimatedTotalCost:0.00} {q.Currency}.",
            new { requestId = r.Id, quotationId = q.Id }, ct);

    public async Task QuotationSubmittedAsync(CharterQuotation q, CharterRequest r, CancellationToken ct) =>
        await SendAsync([r.ClientUserId], $"quotation-submitted:{q.Id}:{q.SubmittedAt:O}", NotificationType.CharterQuotationSubmitted,
            q.CounterTotalCost == q.EstimatedTotalCost ? "Your offer was accepted" : "Quotation received",
            q.CounterTotalCost == q.EstimatedTotalCost
                ? $"The company agreed to your offer of {q.EstimatedTotalCost:0.00} {q.Currency} for request {r.ReferenceNumber}. Accept the quotation to book."
                : $"A quotation for request {r.ReferenceNumber} is ready: {q.EstimatedTotalCost:0.00} {q.Currency}.",
            new { requestId = r.Id, quotationId = q.Id }, ct);

    public async Task QuotationDecisionAsync(CharterQuotation q, CharterRequest r, bool accepted, CancellationToken ct) =>
        await SendAsync(await CompanyOwnerAsync(q.CompanyId, ct),
            $"quotation-{(accepted ? "accepted" : "rejected")}:{q.Id}",
            accepted ? NotificationType.CharterQuotationAccepted : NotificationType.CharterQuotationRejected,
            accepted ? "Quotation accepted" : "Quotation rejected",
            $"Your quotation for request {r.ReferenceNumber} was {(accepted ? "accepted" : "rejected")}.",
            new { requestId = r.Id, quotationId = q.Id }, ct);

    public async Task BookingConfirmedAsync(CharterBooking b, CancellationToken ct) =>
        await SendAsync([b.ClientUserId], $"booking-confirmed:{b.Id}", NotificationType.CharterBookingConfirmed,
            "Booking confirmed", $"Booking {b.ReferenceNumber} is confirmed.", new { bookingId = b.Id }, ct);

    public async Task BookingCancelledAsync(CharterBooking b, Guid cancelledBy, CancellationToken ct)
    {
        var owners = await CompanyOwnerAsync(b.CompanyId, ct);
        var recipients = owners.Concat([b.ClientUserId]).Where(u => u != cancelledBy).Distinct().ToList();
        recipients.AddRange(await _recipients.ResolveSuperuserIdsAsync(ct));

        await SendAsync(recipients.Where(u => u != cancelledBy).Distinct(), $"booking-cancelled:{b.Id}",
            NotificationType.CharterBookingCancelled, "Booking cancelled",
            $"Booking {b.ReferenceNumber} was cancelled.", new { bookingId = b.Id }, ct);
    }

    // A company declining tells the client; QuotationDecisionAsync (which tells the company) was wrongly used for this.
    public async Task QuotationDeclinedAsync(CharterQuotation q, CharterRequest r, CancellationToken ct) =>
        await SendAsync([r.ClientUserId], $"quotation-declined:{q.Id}", NotificationType.CharterQuotationDeclined,
            "Quotation declined", $"The company declined to quote on request {r.ReferenceNumber}. You can ask another vessel.",
            new { requestId = r.Id, quotationId = q.Id }, ct);

    /// <summary>Started/completed: tells the other side (client and company owner), never the person who did it.</summary>
    public async Task BookingProgressAsync(CharterBooking b, bool completed, Guid actorId, CancellationToken ct)
    {
        var word = completed ? "completed" : "started";
        var recipients = (await CompanyOwnerAsync(b.CompanyId, ct)).Concat([b.ClientUserId]).Where(u => u != actorId);
        await SendAsync(recipients, $"booking-{word}:{b.Id}",
            completed ? NotificationType.CharterBookingCompleted : NotificationType.CharterBookingStarted,
            completed ? "Charter completed" : "Charter started", $"Booking {b.ReferenceNumber} is {(completed ? "completed" : "now in progress")}.",
            new { bookingId = b.Id }, ct);
    }

    public async Task RequestStatusChangedAsync(CharterRequest r, CancellationToken ct) =>
        await SendAsync([r.ClientUserId], $"request-status:{r.Id}:{r.Status}:{DateTime.UtcNow.Ticks}", NotificationType.CharterRequestUpdated,
            "Request updated", $"Request {r.ReferenceNumber} is now {r.Status}.", new { requestId = r.Id }, ct);

    public async Task CompanyReviewedAsync(Company c, CancellationToken ct)
    {
        var ok = c.ApprovalStatus == ApprovalState.Approved;
        await SendAsync([c.OwnerUserId], $"company-review:{c.Id}:{DateTime.UtcNow.Ticks}", NotificationType.CharterApprovalChanged,
            ok ? "Company approved" : "Company rejected",
            ok ? $"{c.Name} is approved. Your vessels can now be listed and matched."
               : $"{c.Name} was rejected{(string.IsNullOrWhiteSpace(c.RejectionReason) ? "." : ": " + c.RejectionReason)}",
            new { companyId = c.Id }, ct);
    }

    public async Task VesselReviewedAsync(Vessel v, CancellationToken ct)
    {
        if (v.CompanyId is null) return;
        var ok = v.ApprovalStatus == ApprovalState.Approved;
        await SendAsync(await CompanyOwnerAsync(v.CompanyId.Value, ct), $"vessel-review:{v.Id}:{DateTime.UtcNow.Ticks}",
            NotificationType.CharterApprovalChanged, ok ? "Vessel approved" : "Vessel rejected",
            ok ? $"{v.Name} is approved and now listed." : $"{v.Name} was not approved.", new { vesselId = v.Id }, ct);
    }

    /// <summary>An owner changed a reviewed vessel, so it waits for approval again.</summary>
    public async Task VesselEditedAsync(Vessel v, CancellationToken ct) =>
        await SendAsync(await _recipients.ResolveSuperuserIdsAsync(ct), $"vessel-edited:{v.Id}:{DateTime.UtcNow.Ticks}",
            NotificationType.CharterApprovalChanged, "Vessel edited, approval needed",
            $"{v.Name} was edited by its owner and is hidden until you approve it.", new { vesselId = v.Id }, ct);

    public async Task ChatMessageAsync(CharterMessage m, CharterRequest r, Guid recipient, CancellationToken ct) =>
        await SendAsync([recipient], $"chat:{m.Id}", NotificationType.CharterChatMessage, "New message",
            $"New message on request {r.ReferenceNumber}.", new { requestId = r.Id, quotationId = m.QuotationId }, ct);

    public async Task DocumentExpiringAsync(VesselDocument d, Vessel v, Guid ownerUserId, CancellationToken ct) =>
        await SendAsync([ownerUserId], $"doc-expiring:{d.Id}", NotificationType.CharterDocumentExpiring, "Document expiring soon",
            $"{d.DocType} for {v.Name} expires on {d.ExpiresOn:yyyy-MM-dd}. Upload a renewed copy.", new { vesselId = v.Id }, ct);

    private async Task<List<Guid>> CompanyOwnerAsync(Guid companyId, CancellationToken ct) =>
        await _db.Companies.AsNoTracking().Where(c => c.Id == companyId).Select(c => c.OwnerUserId).ToListAsync(ct);

    private async Task SendAsync(
        IEnumerable<Guid> userIds, string eventKey, string type, string title, string message, object payload, CancellationToken ct)
    {
        try
        {
            var tag = $"\"eventKey\":\"{eventKey}\"";
            var requests = new List<CreateNotificationRequest>();

            foreach (var userId in userIds.Distinct())
            {
                var duplicate = await _db.Notifications.AsNoTracking().AnyAsync(
                    n => n.UserId == userId && n.NotificationType == type && n.Payload != null && n.Payload.Contains(tag), ct);
                if (duplicate) continue;

                var json = System.Text.Json.JsonSerializer.Serialize(new { eventKey, data = payload });
                requests.Add(new CreateNotificationRequest(userId, title, message, type, json));
            }

            await _dispatcher.DispatchAsync(requests, ct);

            // Same message by email, for the people who were actually notified (duplicates were skipped above).
            var ids = requests.Select(r => r.UserId).ToList();
            var emails = await _db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).Select(u => u.Email).ToListAsync(ct);
            foreach (var to in emails.Where(e => !string.IsNullOrWhiteSpace(e)))
                await _email.SendAsync(to!, title, message, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not send charter notification {Type} ({Key}).", type, eventKey);
        }
    }
}
