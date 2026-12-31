using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seasbroker.Modules.Charter.Application;

namespace Seasbroker.Modules.Charter.Controllers;

/// <summary>Public marketplace: configuration, vessel browsing and the match preview behind the search panel.</summary>
[ApiController]
[AllowAnonymous]
[Tags("Charter - Public")]
[Route("api/charter")]
public class CharterPublicController : ControllerBase
{
    private readonly ICharterAdminService _admin;
    private readonly ICharterVesselService _vessels;
    private readonly ICharterRequestService _requests;
    private readonly ICharterUser _user;

    public CharterPublicController(ICharterAdminService admin, ICharterVesselService vessels, ICharterRequestService requests, ICharterUser user)
    {
        _admin = admin;
        _vessels = vessels;
        _requests = requests;
        _user = user;
    }

    /// <summary>Currency, operating areas, vessel types/statuses and cancellation rules.</summary>
    [HttpGet("config")]
    public async Task<ActionResult<CharterConfigDto>> Config(CancellationToken ct) => Ok(await _admin.GetConfigAsync(ct));

    /// <summary>Approved charter vessels. With startDate + durationDays, availabilityStatus reflects that range.</summary>
    [HttpGet("vessels")]
    public async Task<ActionResult<PagedResult<CharterVesselDto>>> Vessels(
        [FromQuery] string? area, [FromQuery] string? vesselType, [FromQuery] double? minCapacity,
        [FromQuery] DateTime? startDate, [FromQuery] int? durationDays, [FromQuery] Guid? companyId, [FromQuery] string? status,
        [FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int perPage = 20, CancellationToken ct = default)
    {
        // Technical filters arrive as spec_<field>=value, e.g. spec_bollardPull=50 (at least) or spec_fifi=true.
        var specs = Request.Query.Where(p => p.Key.StartsWith("spec_") && !string.IsNullOrWhiteSpace(p.Value))
            .ToDictionary(p => p.Key[5..], p => p.Value.ToString());
        return Ok(await _vessels.SearchPublicAsync(
            new VesselSearch(area, vesselType, minCapacity, startDate, durationDays, companyId, status, page, perPage, q, specs), ct));
    }

    [HttpGet("vessels/{id:guid}")]
    public async Task<ActionResult<CharterVesselDto>> Vessel(
        Guid id, [FromQuery] DateTime? startDate, [FromQuery] int? durationDays, CancellationToken ct) =>
        Ok(await _vessels.GetPublicAsync(id, startDate, durationDays, ct));

    [HttpGet("vessels/{id:guid}/images/{imageId:guid}")]
    [ResponseCache(Duration = 3600)]
    public async Task<IActionResult> Image(Guid id, Guid imageId, CancellationToken ct)
    {
        var (stream, contentType) = await _vessels.OpenImageAsync(id, imageId, ct);
        return File(stream, contentType);
    }

    /// <summary>Ranks up to three vessels for the criteria without saving anything.</summary>
    [HttpPost("matches/preview")]
    public async Task<ActionResult<IReadOnlyList<CharterMatchDto>>> Preview([FromBody] FindMatchesRequest request, CancellationToken ct) =>
        Ok(await _requests.PreviewAsync(request, ct, _user.UserId));
}
