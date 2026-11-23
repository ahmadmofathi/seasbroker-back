using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seasbroker.Modules.Charter.Application;

namespace Seasbroker.Modules.Charter.Controllers;

public class SetStatusRequest
{
    public string Status { get; set; } = string.Empty;
}

/// <summary>Superuser-only view and control of the whole charter marketplace.</summary>
[ApiController]
[Authorize(Policy = CharterConstants.SuperuserPolicy)]
[Tags("Charter - Admin")]
[Route("api/charter/admin")]
public class CharterAdminController : ControllerBase
{
    private readonly ICharterUser _user;
    private readonly ICharterAdminService _admin;
    private readonly ICharterRequestService _requests;
    private readonly ICharterQuotationService _quotations;
    private readonly ICharterBookingService _bookings;
    private readonly ICharterVesselService _vessels;

    public CharterAdminController(
        ICharterUser user, ICharterAdminService admin, ICharterRequestService requests,
        ICharterQuotationService quotations, ICharterBookingService bookings, ICharterVesselService vessels)
    {
        _user = user;
        _admin = admin;
        _requests = requests;
        _quotations = quotations;
        _bookings = bookings;
        _vessels = vessels;
    }

    private BookingActor Actor() => BookingActor.Admin(_user.RequireUserId());

    /// <summary>Dashboard metrics and status breakdowns used for reports.</summary>
    [HttpGet("stats")]
    public async Task<ActionResult<CharterStatsDto>> Stats(CancellationToken ct) => Ok(await _admin.GetStatsAsync(ct));

    // ---- companies ----------------------------------------------------------------------------------------

    [HttpGet("companies")]
    public async Task<ActionResult<PagedResult<CompanyDto>>> Companies(
        [FromQuery] string? approvalStatus, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int perPage = 20, CancellationToken ct = default) =>
        Ok(await _admin.ListCompaniesAsync(approvalStatus, search, page, perPage, ct));

    [HttpGet("companies/{id:guid}")]
    public async Task<ActionResult<CompanyDto>> Company(Guid id, CancellationToken ct) => Ok(await _admin.GetCompanyAsync(id, ct));

    [HttpPost("companies/{id:guid}/approve")]
    public async Task<ActionResult<CompanyDto>> ApproveCompany(Guid id, CancellationToken ct) =>
        Ok(await _admin.SetCompanyApprovalAsync(id, true, null, ct));

    [HttpPost("companies/{id:guid}/reject")]
    public async Task<ActionResult<CompanyDto>> RejectCompany(Guid id, [FromBody] ReasonRequest body, CancellationToken ct) =>
        Ok(await _admin.SetCompanyApprovalAsync(id, false, body.Reason, ct));

    // ---- vessels ------------------------------------------------------------------------------------------

    [HttpGet("vessels")]
    public async Task<ActionResult<PagedResult<CharterVesselDto>>> Vessels(
        [FromQuery] string? approvalStatus, [FromQuery] string? status, [FromQuery] Guid? companyId, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int perPage = 20, CancellationToken ct = default) =>
        Ok(await _admin.ListVesselsAsync(approvalStatus, status, companyId, search, page, perPage, ct));

    [HttpGet("vessels/{id:guid}")]
    public async Task<ActionResult<CharterVesselDto>> Vessel(Guid id, CancellationToken ct) => Ok(await _admin.GetVesselAsync(id, ct));

    [HttpGet("vessels/{id:guid}/documents/{documentId:guid}")]
    public async Task<IActionResult> Document(Guid id, Guid documentId, CancellationToken ct)
    {
        var (stream, name) = await _vessels.OpenDocumentAsync(null, id, documentId, ct);
        return File(stream, "application/pdf", name);
    }

    [HttpPost("vessels/{id:guid}/approve")]
    public async Task<ActionResult<CharterVesselDto>> ApproveVessel(Guid id, CancellationToken ct) =>
        Ok(await _admin.SetVesselApprovalAsync(id, true, ct));

    [HttpPost("vessels/{id:guid}/reject")]
    public async Task<ActionResult<CharterVesselDto>> RejectVessel(Guid id, CancellationToken ct) =>
        Ok(await _admin.SetVesselApprovalAsync(id, false, ct));

    [HttpPost("vessels/{id:guid}/status")]
    public async Task<ActionResult<CharterVesselDto>> SetVesselStatus(Guid id, [FromBody] SetStatusRequest body, CancellationToken ct) =>
        Ok(await _admin.SetVesselStatusAsync(id, body.Status, ct));

    // ---- requests / matches / quotations / bookings --------------------------------------------------------

    [HttpGet("requests")]
    public async Task<ActionResult<PagedResult<CharterRequestDto>>> Requests(
        [FromQuery] string? status, [FromQuery] string? area, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int perPage = 20, CancellationToken ct = default) =>
        Ok(await _requests.ListAllAsync(status, area, search, page, perPage, ct));

    [HttpGet("requests/{id:guid}")]
    public async Task<ActionResult<CharterRequestDto>> Request(Guid id, CancellationToken ct) => Ok(await _requests.GetAnyAsync(id, ct));

    [HttpPost("requests/{id:guid}/status")]
    public async Task<ActionResult<CharterRequestDto>> SetRequestStatus(Guid id, [FromBody] SetStatusRequest body, CancellationToken ct) =>
        Ok(await _requests.AdminSetStatusAsync(id, body.Status, ct));

    [HttpPost("requests/{id:guid}/rematch")]
    public async Task<ActionResult<CharterRequestDto>> Rematch(Guid id, CancellationToken ct) =>
        Ok(await _requests.RematchAsync(null, id, ct));

    /// <summary>Stored matching results, newest first; optionally for one request.</summary>
    [HttpGet("matches")]
    public async Task<ActionResult<IReadOnlyList<CharterMatchDto>>> Matches(
        [FromQuery] Guid? requestId, [FromQuery] int take = 50, CancellationToken ct = default) =>
        Ok(await _requests.ListMatchesAsync(requestId, take, ct));

    [HttpGet("quotations")]
    public async Task<ActionResult<PagedResult<CharterQuotationDto>>> Quotations(
        [FromQuery] string? status, [FromQuery] Guid? companyId, [FromQuery] Guid? requestId,
        [FromQuery] int page = 1, [FromQuery] int perPage = 20, CancellationToken ct = default) =>
        Ok(await _quotations.ListAllAsync(status, companyId, requestId, page, perPage, ct));

    [HttpGet("bookings")]
    public async Task<ActionResult<PagedResult<CharterBookingDto>>> Bookings(
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int perPage = 20, CancellationToken ct = default) =>
        Ok(await _bookings.ListAsync(Actor(), status, page, perPage, ct));

    [HttpGet("bookings/{id:guid}")]
    public async Task<ActionResult<CharterBookingDto>> Booking(Guid id, CancellationToken ct) =>
        Ok(await _bookings.GetAsync(Actor(), id, ct));

    [HttpPost("bookings/{id:guid}/confirm")]
    public async Task<ActionResult<CharterBookingDto>> Confirm(Guid id, CancellationToken ct) =>
        Ok(await _bookings.ConfirmAsync(Actor(), id, ct));

    [HttpPost("bookings/{id:guid}/start")]
    public async Task<ActionResult<CharterBookingDto>> Start(Guid id, CancellationToken ct) =>
        Ok(await _bookings.StartAsync(Actor(), id, ct));

    [HttpPost("bookings/{id:guid}/complete")]
    public async Task<ActionResult<CharterBookingDto>> Complete(Guid id, CancellationToken ct) =>
        Ok(await _bookings.CompleteAsync(Actor(), id, ct));

    [HttpPost("bookings/{id:guid}/cancel")]
    public async Task<ActionResult<CharterBookingDto>> Cancel(Guid id, [FromBody] ReasonRequest? body, CancellationToken ct) =>
        Ok(await _bookings.CancelAsync(Actor(), id, body?.Reason, ct));
}
