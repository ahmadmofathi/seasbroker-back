using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Seasbroker.Modules.Charter.Application;

namespace Seasbroker.Modules.Charter.Controllers;

/// <summary>A vessel-owning company's own fleet, incoming requests, quotations and bookings.</summary>
[ApiController]
[Authorize(Policy = CharterConstants.CompanyPolicy)]
[Tags("Charter - Company")]
[Route("api/charter/company")]
public class CharterCompanyController : ControllerBase
{
    private readonly ICharterUser _user;
    private readonly ICharterAdminService _admin;
    private readonly ICharterVesselService _vessels;
    private readonly ICharterRequestService _requests;
    private readonly ICharterQuotationService _quotations;
    private readonly ICharterBookingService _bookings;
    private readonly ICharterChatService _chat;

    public CharterCompanyController(
        ICharterUser user, ICharterAdminService admin, ICharterVesselService vessels,
        ICharterRequestService requests, ICharterQuotationService quotations, ICharterBookingService bookings,
        ICharterChatService chat)
    {
        _user = user;
        _admin = admin;
        _vessels = vessels;
        _requests = requests;
        _quotations = quotations;
        _bookings = bookings;
        _chat = chat;
    }

    private Task<Seasbroker.Infrastructure.Persistence.Entities.Company> CompanyAsync(CancellationToken ct) => _user.RequireCompanyAsync(ct);

    private async Task<BookingActor> ActorAsync(CancellationToken ct) =>
        BookingActor.ForCompany(_user.RequireUserId(), (await CompanyAsync(ct)).Id);

    // ---- profile ----------------------------------------------------------------------------------------

    [HttpGet("profile")]
    public async Task<ActionResult<CompanyDto>> Profile(CancellationToken ct) =>
        Ok(await _admin.GetOwnCompanyAsync(await CompanyAsync(ct), ct));

    [HttpPatch("profile")]
    public async Task<ActionResult<CompanyDto>> UpdateProfile([FromBody] UpdateCompanyRequest body, CancellationToken ct) =>
        Ok(await _admin.UpdateOwnCompanyAsync(await CompanyAsync(ct), body, ct));

    // ---- vessels ----------------------------------------------------------------------------------------

    [HttpGet("vessels")]
    public async Task<ActionResult<PagedResult<CharterVesselDto>>> Vessels(
        [FromQuery] int page = 1, [FromQuery] int perPage = 50, CancellationToken ct = default) =>
        Ok(await _vessels.ListForCompanyAsync(await CompanyAsync(ct), page, perPage, ct));

    [HttpGet("vessels/{id:guid}")]
    public async Task<ActionResult<CharterVesselDto>> Vessel(Guid id, CancellationToken ct) =>
        Ok(await _vessels.GetForCompanyAsync(await CompanyAsync(ct), id, ct));

    /// <summary>Registers a vessel. It stays out of matching until an administrator approves it.</summary>
    [HttpPost("vessels")]
    public async Task<ActionResult<CharterVesselDto>> CreateVessel([FromBody] SaveVesselRequest body, CancellationToken ct) =>
        Ok(await _vessels.CreateAsync(await CompanyAsync(ct), body, ct));

    [HttpPatch("vessels/{id:guid}")]
    public async Task<ActionResult<CharterVesselDto>> UpdateVessel(Guid id, [FromBody] SaveVesselRequest body, CancellationToken ct) =>
        Ok(await _vessels.UpdateAsync(await CompanyAsync(ct), id, body, ct));

    [HttpDelete("vessels/{id:guid}")]
    public async Task<IActionResult> DeactivateVessel(Guid id, CancellationToken ct)
    {
        await _vessels.DeactivateAsync(await CompanyAsync(ct), id, ct);
        return NoContent();
    }

    [HttpPost("vessels/{id:guid}/images")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<CharterVesselDto>> AddImage(Guid id, IFormFile file, CancellationToken ct) =>
        Ok(await _vessels.AddImageAsync(await CompanyAsync(ct), id, file, ct));

    [HttpDelete("vessels/{id:guid}/images/{imageId:guid}")]
    public async Task<IActionResult> RemoveImage(Guid id, Guid imageId, CancellationToken ct)
    {
        await _vessels.RemoveImageAsync(await CompanyAsync(ct), id, imageId, ct);
        return NoContent();
    }

    [HttpPost("vessels/{id:guid}/documents")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<ActionResult<CharterVesselDto>> AddDocument(
        Guid id, [FromForm] string? docType, [FromForm] DateTime expiresOn, IFormFile file, CancellationToken ct) =>
        Ok(await _vessels.AddDocumentAsync(await CompanyAsync(ct), id, docType, expiresOn, file, ct));

    [HttpDelete("vessels/{id:guid}/documents/{documentId:guid}")]
    public async Task<IActionResult> RemoveDocument(Guid id, Guid documentId, CancellationToken ct)
    {
        await _vessels.RemoveDocumentAsync(await CompanyAsync(ct), id, documentId, ct);
        return NoContent();
    }

    [HttpGet("vessels/{id:guid}/documents/{documentId:guid}")]
    public async Task<IActionResult> Document(Guid id, Guid documentId, CancellationToken ct)
    {
        var (stream, name) = await _vessels.OpenDocumentAsync((await CompanyAsync(ct)).Id, id, documentId, ct);
        return File(stream, "application/pdf", name);
    }

    [HttpGet("vessels/{id:guid}/availability")]
    public async Task<ActionResult<IReadOnlyList<AvailabilityWindowDto>>> Windows(Guid id, CancellationToken ct) =>
        Ok(await _vessels.ListWindowsAsync(await CompanyAsync(ct), id, ct));

    [HttpPost("vessels/{id:guid}/availability")]
    public async Task<ActionResult<AvailabilityWindowDto>> AddWindow(Guid id, [FromBody] SaveAvailabilityRequest body, CancellationToken ct) =>
        Ok(await _vessels.AddWindowAsync(await CompanyAsync(ct), id, body, ct));

    [HttpDelete("vessels/{id:guid}/availability/{windowId:guid}")]
    public async Task<IActionResult> RemoveWindow(Guid id, Guid windowId, CancellationToken ct)
    {
        await _vessels.RemoveWindowAsync(await CompanyAsync(ct), id, windowId, ct);
        return NoContent();
    }

    // ---- requests ---------------------------------------------------------------------------------------

    /// <summary>Requests for which one of this company's vessels was matched or quoted.</summary>
    [HttpGet("requests")]
    public async Task<ActionResult<PagedResult<CharterRequestDto>>> Requests(
        [FromQuery] int page = 1, [FromQuery] int perPage = 20, CancellationToken ct = default) =>
        Ok(await _requests.ListForCompanyAsync(await CompanyAsync(ct), page, perPage, ct));

    [HttpGet("requests/{id:guid}")]
    public async Task<ActionResult<CharterRequestDto>> Request(Guid id, CancellationToken ct) =>
        Ok(await _requests.GetForCompanyAsync(await CompanyAsync(ct), id, ct));

    // ---- quotations -------------------------------------------------------------------------------------

    [HttpGet("quotations")]
    public async Task<ActionResult<PagedResult<CharterQuotationDto>>> Quotations(
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int perPage = 20, CancellationToken ct = default) =>
        Ok(await _quotations.ListForCompanyAsync(await CompanyAsync(ct), status, page, perPage, ct));

    [HttpGet("quotations/{id:guid}")]
    public async Task<ActionResult<CharterQuotationDto>> Quotation(Guid id, CancellationToken ct) =>
        Ok(await _quotations.GetForCompanyAsync(await CompanyAsync(ct), id, ct));

    [HttpGet("quotations/{id:guid}/messages")]
    public async Task<ActionResult<IReadOnlyList<CharterMessageDto>>> Messages(Guid id, CancellationToken ct) =>
        Ok(await _chat.ListAsync(_user.RequireUserId(), id, ct));

    [HttpPost("quotations/{id:guid}/messages")]
    public async Task<ActionResult<CharterMessageDto>> SendMessage(Guid id, [FromBody] SendMessageRequest body, CancellationToken ct) =>
        Ok(await _chat.SendAsync(_user.RequireUserId(), id, body.Body, ct));

    [HttpPost("quotations/{id:guid}/submit")]
    public async Task<ActionResult<CharterQuotationDto>> Submit(Guid id, [FromBody] SubmitQuotationRequest body, CancellationToken ct) =>
        Ok(await _quotations.SubmitAsync(await CompanyAsync(ct), id, body, ct));

    [HttpPost("quotations/{id:guid}/decline")]
    public async Task<ActionResult<CharterQuotationDto>> Decline(Guid id, [FromBody] ReasonRequest? body, CancellationToken ct) =>
        Ok(await _quotations.DeclineAsync(await CompanyAsync(ct), id, body?.Reason, ct));

    // ---- bookings ---------------------------------------------------------------------------------------

    [HttpGet("bookings")]
    public async Task<ActionResult<PagedResult<CharterBookingDto>>> Bookings(
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int perPage = 20, CancellationToken ct = default) =>
        Ok(await _bookings.ListAsync(await ActorAsync(ct), status, page, perPage, ct));

    [HttpGet("bookings/{id:guid}")]
    public async Task<ActionResult<CharterBookingDto>> Booking(Guid id, CancellationToken ct) =>
        Ok(await _bookings.GetAsync(await ActorAsync(ct), id, ct));

    [HttpPost("bookings/{id:guid}/confirm")]
    public async Task<ActionResult<CharterBookingDto>> Confirm(Guid id, CancellationToken ct) =>
        Ok(await _bookings.ConfirmAsync(await ActorAsync(ct), id, ct));

    [HttpPost("bookings/{id:guid}/start")]
    public async Task<ActionResult<CharterBookingDto>> Start(Guid id, CancellationToken ct) =>
        Ok(await _bookings.StartAsync(await ActorAsync(ct), id, ct));

    [HttpPost("bookings/{id:guid}/complete")]
    public async Task<ActionResult<CharterBookingDto>> Complete(Guid id, CancellationToken ct) =>
        Ok(await _bookings.CompleteAsync(await ActorAsync(ct), id, ct));

    [HttpPost("bookings/{id:guid}/cancel")]
    public async Task<ActionResult<CharterBookingDto>> Cancel(Guid id, [FromBody] ReasonRequest? body, CancellationToken ct) =>
        Ok(await _bookings.CancelAsync(await ActorAsync(ct), id, body?.Reason, ct));
}
