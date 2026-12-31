using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seasbroker.Modules.Charter.Application;

namespace Seasbroker.Modules.Charter.Controllers;

/// <summary>A client's own charter requests, quotations and bookings. Everything is scoped to the signed-in client.</summary>
[ApiController]
[Authorize(Policy = CharterConstants.ClientPolicy)]
[Tags("Charter - Client")]
[Route("api/charter")]
public class CharterClientController : ControllerBase
{
    private readonly ICharterUser _user;
    private readonly ICharterRequestService _requests;
    private readonly ICharterQuotationService _quotations;
    private readonly ICharterBookingService _bookings;
    private readonly ICharterChatService _chat;

    public CharterClientController(
        ICharterUser user, ICharterRequestService requests, ICharterQuotationService quotations, ICharterBookingService bookings,
        ICharterChatService chat)
    {
        _user = user;
        _requests = requests;
        _quotations = quotations;
        _bookings = bookings;
        _chat = chat;
    }

    [HttpGet("quotations/{id:guid}/messages")]
    public async Task<ActionResult<IReadOnlyList<CharterMessageDto>>> Messages(Guid id, CancellationToken ct) =>
        Ok(await _chat.ListAsync(_user.RequireUserId(), id, ct));

    [HttpPost("quotations/{id:guid}/messages")]
    public async Task<ActionResult<CharterMessageDto>> SendMessage(Guid id, [FromBody] SendMessageRequest body, CancellationToken ct) =>
        Ok(await _chat.SendAsync(_user.RequireUserId(), id, body.Body, ct));

    [HttpPost("requests")]
    public async Task<ActionResult<CharterRequestDto>> Create([FromBody] CreateCharterRequestRequest request, CancellationToken ct) =>
        Ok(await _requests.CreateAsync(_user.RequireUserId(), request, ct));

    [HttpPut("requests/{id:guid}")]
    public async Task<ActionResult<CharterRequestDto>> UpdateDraft(Guid id, [FromBody] CreateCharterRequestRequest request, CancellationToken ct) =>
        Ok(await _requests.UpdateDraftAsync(_user.RequireUserId(), id, request, ct));

    [HttpPost("requests/{id:guid}/submit")]
    public async Task<ActionResult<CharterRequestDto>> Submit(Guid id, CancellationToken ct) =>
        Ok(await _requests.SubmitAsync(_user.RequireUserId(), id, ct));

    [HttpGet("requests")]
    public async Task<ActionResult<PagedResult<CharterRequestDto>>> List(
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int perPage = 20, CancellationToken ct = default) =>
        Ok(await _requests.ListForClientAsync(_user.RequireUserId(), status, page, perPage, ct));

    /// <summary>Request detail including the ranked matches.</summary>
    [HttpGet("requests/{id:guid}")]
    public async Task<ActionResult<CharterRequestDto>> Get(Guid id, CancellationToken ct) =>
        Ok(await _requests.GetForClientAsync(_user.RequireUserId(), id, ct));

    [HttpPost("requests/{id:guid}/cancel")]
    public async Task<ActionResult<CharterRequestDto>> Cancel(Guid id, CancellationToken ct) =>
        Ok(await _requests.CancelAsync(_user.RequireUserId(), id, ct));

    [HttpPost("requests/{id:guid}/rematch")]
    public async Task<ActionResult<CharterRequestDto>> Rematch(Guid id, CancellationToken ct) =>
        Ok(await _requests.RematchAsync(_user.RequireUserId(), id, ct));

    /// <summary>Asks the company behind one of the request's matches for a formal quotation.</summary>
    [HttpPost("requests/{id:guid}/quotations")]
    public async Task<ActionResult<CharterQuotationDto>> RequestQuotation(
        Guid id, [FromBody] RequestQuotationRequest body, CancellationToken ct) =>
        Ok(await _quotations.RequestAsync(_user.RequireUserId(), id, body.MatchResultId, ct));

    /// <summary>All quotations for a request (cheapest first), including history, for side-by-side comparison.</summary>
    [HttpGet("requests/{id:guid}/quotations")]
    public async Task<ActionResult<IReadOnlyList<CharterQuotationDto>>> Quotations(Guid id, CancellationToken ct) =>
        Ok(await _quotations.ListForRequestAsync(_user.RequireUserId(), id, ct));

    [HttpGet("quotations/{id:guid}")]
    public async Task<ActionResult<CharterQuotationDto>> Quotation(Guid id, CancellationToken ct) =>
        Ok(await _quotations.GetForClientAsync(_user.RequireUserId(), id, ct));

    /// <summary>Accepts a quotation and creates the booking (vessel is reserved for the requested dates).</summary>
    [HttpPost("quotations/{id:guid}/accept")]
    public async Task<ActionResult<CharterBookingDto>> Accept(Guid id, CancellationToken ct) =>
        Ok(await _quotations.AcceptAsync(_user.RequireUserId(), id, ct));

    [HttpPost("quotations/{id:guid}/reject")]
    public async Task<ActionResult<CharterQuotationDto>> Reject(Guid id, [FromBody] ReasonRequest? body, CancellationToken ct) =>
        Ok(await _quotations.RejectAsync(_user.RequireUserId(), id, body?.Reason, ct));

    /// <summary>Answers a quotation with the client's own price; the owner and the administrators are notified.</summary>
    [HttpPost("quotations/{id:guid}/counter")]
    public async Task<ActionResult<CharterQuotationDto>> Counter(Guid id, [FromBody] CounterOfferRequest body, CancellationToken ct) =>
        Ok(await _quotations.CounterAsync(_user.RequireUserId(), id, body, ct));

    [HttpGet("bookings")]
    public async Task<ActionResult<PagedResult<CharterBookingDto>>> Bookings(
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int perPage = 20, CancellationToken ct = default) =>
        Ok(await _bookings.ListAsync(BookingActor.Client(_user.RequireUserId()), status, page, perPage, ct));

    [HttpGet("bookings/{id:guid}")]
    public async Task<ActionResult<CharterBookingDto>> Booking(Guid id, CancellationToken ct) =>
        Ok(await _bookings.GetAsync(BookingActor.Client(_user.RequireUserId()), id, ct));

    [HttpPost("bookings/{id:guid}/cancel")]
    public async Task<ActionResult<CharterBookingDto>> CancelBooking(Guid id, [FromBody] ReasonRequest? body, CancellationToken ct) =>
        Ok(await _bookings.CancelAsync(BookingActor.Client(_user.RequireUserId()), id, body?.Reason, ct));
}
