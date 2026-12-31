using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Seasbroker.Infrastructure.Persistence;
using Seasbroker.Infrastructure.Persistence.Entities;

namespace Seasbroker.Modules.Charter.Application;

public interface ICharterRequestService
{
    Task<CharterRequestDto> CreateAsync(Guid clientId, CreateCharterRequestRequest request, CancellationToken ct);
    Task<CharterRequestDto> UpdateDraftAsync(Guid clientId, Guid id, CreateCharterRequestRequest request, CancellationToken ct);
    Task<CharterRequestDto> SubmitAsync(Guid clientId, Guid id, CancellationToken ct);
    Task<CharterRequestDto> GetForClientAsync(Guid clientId, Guid id, CancellationToken ct);
    Task<PagedResult<CharterRequestDto>> ListForClientAsync(Guid clientId, string? status, int page, int perPage, CancellationToken ct);
    Task<CharterRequestDto> CancelAsync(Guid clientId, Guid id, CancellationToken ct);
    Task<CharterRequestDto> RematchAsync(Guid? clientId, Guid id, CancellationToken ct);

    /// <summary>Anonymous-friendly ranking for the search panel; nothing is stored.</summary>
    Task<IReadOnlyList<CharterMatchDto>> PreviewAsync(FindMatchesRequest request, CancellationToken ct, Guid? clientUserId = null);

    // Company view: only requests that have a recommendation or quotation for one of the company's vessels.
    Task<PagedResult<CharterRequestDto>> ListForCompanyAsync(Company company, int page, int perPage, CancellationToken ct);
    Task<CharterRequestDto> GetForCompanyAsync(Company company, Guid id, CancellationToken ct);

    // Admin
    Task<PagedResult<CharterRequestDto>> ListAllAsync(string? status, string? area, string? search, int page, int perPage, CancellationToken ct);
    Task<CharterRequestDto> GetAnyAsync(Guid id, CancellationToken ct);
    Task<CharterRequestDto> AdminSetStatusAsync(Guid id, string status, CancellationToken ct);
    Task<IReadOnlyList<CharterMatchDto>> ListMatchesAsync(Guid? requestId, int take, CancellationToken ct);
}

public class CharterRequestService : ICharterRequestService
{
    private readonly SeasbrokerDbContext _db;
    private readonly ICharterSettings _settings;
    private readonly ICharterMatchingService _matching;
    private readonly ICharterVesselService _vessels;
    private readonly ICharterNotifier _notifier;

    public CharterRequestService(
        SeasbrokerDbContext db,
        ICharterSettings settings,
        ICharterMatchingService matching,
        ICharterVesselService vessels,
        ICharterNotifier notifier)
    {
        _db = db;
        _settings = settings;
        _matching = matching;
        _vessels = vessels;
        _notifier = notifier;
    }

    // ---- client ------------------------------------------------------------------------------------

    public async Task<CharterRequestDto> CreateAsync(Guid clientId, CreateCharterRequestRequest r, CancellationToken ct)
    {
        await ValidateAsync(r.Area, r.VesselType, r.DurationDays, r.RequiredCapacity, r.StartDate, r.AdditionalRequirements, ct);

        var now = DateTime.UtcNow;
        var request = new CharterRequest
        {
            ReferenceNumber = CharterRules.NewReference("CH", now),
            ClientUserId = clientId,
            Status = CharterRequestStatus.Draft,
        };
        Apply(request, r);

        _db.CharterRequests.Add(request);
        await _db.SaveChangesAsync(ct);

        return r.Submit ? await SubmitAsync(clientId, request.Id, ct) : (await MapAsync([request], false, ct))[0];
    }

    public async Task<CharterRequestDto> UpdateDraftAsync(Guid clientId, Guid id, CreateCharterRequestRequest r, CancellationToken ct)
    {
        var request = await GetOwnedAsync(clientId, id, ct);
        if (request.Status != CharterRequestStatus.Draft)
            throw CharterException.Conflict("Only draft requests can be edited.");

        await ValidateAsync(r.Area, r.VesselType, r.DurationDays, r.RequiredCapacity, r.StartDate, r.AdditionalRequirements, ct);
        Apply(request, r);
        await _db.SaveChangesAsync(ct);

        return r.Submit ? await SubmitAsync(clientId, id, ct) : (await MapAsync([request], false, ct))[0];
    }

    public async Task<CharterRequestDto> SubmitAsync(Guid clientId, Guid id, CancellationToken ct)
    {
        var request = await GetOwnedAsync(clientId, id, ct);
        if (request.Status != CharterRequestStatus.Draft)
            throw CharterException.Conflict("This request has already been submitted.");

        // Re-validate: a draft may have sat around until its start date passed.
        await ValidateAsync(request.Area, request.VesselType, request.DurationDays, request.RequiredCapacity, request.StartDate,
            request.AdditionalRequirements, ct);

        request.Status = CharterRequestStatus.Submitted;
        request.SubmittedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _notifier.RequestSubmittedAsync(request, ct);

        await RunMatchingAsync(request, ct);
        return (await MapAsync([request], true, ct))[0];
    }

    public async Task<CharterRequestDto> GetForClientAsync(Guid clientId, Guid id, CancellationToken ct)
    {
        var request = await _db.CharterRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id && r.ClientUserId == clientId, ct)
                      ?? throw CharterException.NotFound("The charter request");
        return (await MapAsync([request], true, ct))[0];
    }

    public async Task<PagedResult<CharterRequestDto>> ListForClientAsync(Guid clientId, string? status, int page, int perPage, CancellationToken ct)
    {
        var query = _db.CharterRequests.AsNoTracking().Where(r => r.ClientUserId == clientId);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(r => r.Status == status);
        return await PageAsync(query, page, perPage, ct);
    }

    public async Task<CharterRequestDto> CancelAsync(Guid clientId, Guid id, CancellationToken ct)
    {
        var request = await GetOwnedAsync(clientId, id, ct, track: true);
        if (!CharterRules.CanTransition(request.Status, CharterRequestStatus.Cancelled))
            throw CharterException.Conflict($"A {request.Status} request can't be cancelled.");

        if (await _db.CharterBookings.AnyAsync(b => b.CharterRequestId == id && CharterBookingStatus.Blocking.Contains(b.Status), ct))
            throw CharterException.Conflict("Cancel the booking first.");

        request.Status = CharterRequestStatus.Cancelled;
        var open = await _db.CharterQuotations.Where(q => q.CharterRequestId == id && CharterQuotationStatus.Open.Contains(q.Status)).ToListAsync(ct);
        foreach (var q in open)
        {
            q.Status = CharterQuotationStatus.Withdrawn;
            q.RespondedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);

        return (await MapAsync([request], false, ct))[0];
    }

    public async Task<CharterRequestDto> RematchAsync(Guid? clientId, Guid id, CancellationToken ct)
    {
        var request = await _db.CharterRequests.FirstOrDefaultAsync(
                          r => r.Id == id && (clientId == null || r.ClientUserId == clientId), ct)
                      ?? throw CharterException.NotFound("The charter request");

        if (request.Status is not (CharterRequestStatus.UnderReview or CharterRequestStatus.Matched or CharterRequestStatus.Submitted))
            throw CharterException.Conflict($"A {request.Status} request can't be re-matched.");

        await RunMatchingAsync(request, ct);
        return (await MapAsync([request], true, ct))[0];
    }

    public async Task<IReadOnlyList<CharterMatchDto>> PreviewAsync(FindMatchesRequest r, CancellationToken ct, Guid? clientUserId = null)
    {
        await ValidateAsync(r.Area, r.VesselType, r.DurationDays, r.RequiredCapacity, r.StartDate, null, ct);
        var ranked = await _matching.RankAsync(r.Area!.Trim(), r.VesselType ?? CharterVesselTypes.Any, r.DurationDays, r.RequiredCapacity, r.StartDate, ct, clientUserId);

        var start = CharterRules.NormalizeDate(r.StartDate);
        var dtos = await _vessels.MapAsync(ranked.Select(x => x.Vessel).ToList(), start, start.AddDays(r.DurationDays), ct);

        return ranked.Select((x, i) => new CharterMatchDto
        {
            Id = Guid.Empty,
            Rank = i + 1,
            Label = i == 0 ? "Best Match" : "Alternative",
            Score = x.Score.TotalScore,
            Explanation = x.Score.Explanation,
            Breakdown = x.Score.Breakdown,
            Vessel = dtos.First(d => d.Id == x.Vessel.Id),
            Costs = x.Costs,
        }).ToList();
    }

    // ---- company view --------------------------------------------------------------------------------

    public async Task<PagedResult<CharterRequestDto>> ListForCompanyAsync(Company company, int page, int perPage, CancellationToken ct)
    {
        var query = RelevantToCompany(company.Id);
        var result = await PageAsync(query, page, perPage, ct);
        return result;
    }

    public async Task<CharterRequestDto> GetForCompanyAsync(Company company, Guid id, CancellationToken ct)
    {
        var request = await RelevantToCompany(company.Id).FirstOrDefaultAsync(r => r.Id == id, ct)
                      ?? throw CharterException.NotFound("The charter request");
        // Companies only see their own recommendation, not competitors'.
        var dto = (await MapAsync([request], false, ct))[0];
        var mine = await _db.CharterMatchResults.AsNoTracking().Where(m => m.CharterRequestId == id && m.CompanyId == company.Id).ToListAsync(ct);
        dto.Matches = await MapMatchesAsync(mine, request, ct);
        return dto;
    }

    private IQueryable<CharterRequest> RelevantToCompany(Guid companyId) =>
        _db.CharterRequests.AsNoTracking().Where(r =>
            r.Status != CharterRequestStatus.Draft
            && (_db.CharterMatchResults.Any(m => m.CharterRequestId == r.Id && m.CompanyId == companyId)
                || _db.CharterQuotations.Any(q => q.CharterRequestId == r.Id && q.CompanyId == companyId)));

    // ---- admin -----------------------------------------------------------------------------------------

    public async Task<PagedResult<CharterRequestDto>> ListAllAsync(
        string? status, string? area, string? search, int page, int perPage, CancellationToken ct)
    {
        var query = _db.CharterRequests.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(r => r.Status == status);
        if (!string.IsNullOrWhiteSpace(area)) query = query.Where(r => r.Area == area);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(r => r.ReferenceNumber.Contains(s) || r.Area.Contains(s));
        }

        return await PageAsync(query, page, perPage, ct);
    }

    public async Task<CharterRequestDto> GetAnyAsync(Guid id, CancellationToken ct)
    {
        var request = await _db.CharterRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct)
                      ?? throw CharterException.NotFound("The charter request");
        return (await MapAsync([request], true, ct))[0];
    }

    public async Task<CharterRequestDto> AdminSetStatusAsync(Guid id, string status, CancellationToken ct)
    {
        var request = await _db.CharterRequests.FirstOrDefaultAsync(r => r.Id == id, ct)
                      ?? throw CharterException.NotFound("The charter request");
        if (status is not (CharterRequestStatus.UnderReview or CharterRequestStatus.Rejected or CharterRequestStatus.Cancelled))
            throw new CharterException("Admins can set a request to UnderReview, Rejected or Cancelled.");
        if (!CharterRules.CanTransition(request.Status, status))
            throw CharterException.Conflict($"A {request.Status} request can't move to {status}.");

        request.Status = status;
        if (status is CharterRequestStatus.Rejected or CharterRequestStatus.Cancelled)
        {
            var open = await _db.CharterQuotations.Where(q => q.CharterRequestId == id && CharterQuotationStatus.Open.Contains(q.Status)).ToListAsync(ct);
            foreach (var q in open) { q.Status = CharterQuotationStatus.Withdrawn; q.RespondedAt = DateTime.UtcNow; }
        }

        await _db.SaveChangesAsync(ct);

        await _notifier.RequestStatusChangedAsync(request, ct);
        return (await MapAsync([request], false, ct))[0];
    }

    public async Task<IReadOnlyList<CharterMatchDto>> ListMatchesAsync(Guid? requestId, int take, CancellationToken ct)
    {
        var query = _db.CharterMatchResults.AsNoTracking().AsQueryable();
        if (requestId is not null) query = query.Where(m => m.CharterRequestId == requestId);
        var rows = await query.OrderByDescending(m => m.Created).ThenBy(m => m.Rank).Take(Math.Clamp(take, 1, 200)).ToListAsync(ct);
        return await MapMatchesAsync(rows, null, ct);
    }

    // ---- internals ------------------------------------------------------------------------------------

    private async Task RunMatchingAsync(CharterRequest request, CancellationToken ct)
    {
        var matches = await _matching.RunForRequestAsync(request, ct);

        // Only requests still waiting for a recommendation move on; one that already has quotations keeps its status.
        if (request.Status is CharterRequestStatus.Submitted or CharterRequestStatus.UnderReview or CharterRequestStatus.Matched)
        {
            request.Status = matches.Count > 0 ? CharterRequestStatus.Matched : CharterRequestStatus.UnderReview;
            request.MatchedAt = matches.Count > 0 ? DateTime.UtcNow : request.MatchedAt;
            await _db.SaveChangesAsync(ct);
        }

        await _notifier.MatchFoundAsync(request, matches, ct);
    }

    private async Task<CharterRequest> GetOwnedAsync(Guid clientId, Guid id, CancellationToken ct, bool track = true)
    {
        var query = track ? _db.CharterRequests.AsQueryable() : _db.CharterRequests.AsNoTracking();
        // 404 for other clients' requests so ids can't be probed.
        return await query.FirstOrDefaultAsync(r => r.Id == id && r.ClientUserId == clientId, ct)
               ?? throw CharterException.NotFound("The charter request");
    }

    private static void Apply(CharterRequest request, CreateCharterRequestRequest r)
    {
        request.Area = r.Area!.Trim();
        request.VesselType = string.IsNullOrWhiteSpace(r.VesselType) ? CharterVesselTypes.Any : r.VesselType;
        request.DurationDays = r.DurationDays;
        request.RequiredCapacity = r.RequiredCapacity;
        request.StartDate = CharterRules.NormalizeDate(r.StartDate);
        request.AdditionalRequirements = string.IsNullOrWhiteSpace(r.AdditionalRequirements) ? null : r.AdditionalRequirements.Trim();
    }

    private async Task ValidateAsync(
        string? area, string? vesselType, int durationDays, double capacity, DateTime startDate, string? extra, CancellationToken ct)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(area)) errors.Add("Area is required.");
        else if (!(await _settings.GetAreasAsync(ct)).Any(a => string.Equals(a.Name, area.Trim(), StringComparison.OrdinalIgnoreCase)))
            errors.Add("Area must be one of the available operating areas.");

        if (!string.IsNullOrWhiteSpace(vesselType) &&
            vesselType != CharterVesselTypes.Any && !CharterVesselTypes.Concrete.Contains(vesselType))
            errors.Add("Vessel type must be one of the available types or 'Any'.");

        if (durationDays is < 1 or > 365) errors.Add("Duration must be between 1 and 365 days.");
        // Tonnage is optional: 0 means the client did not ask for a minimum.
        if (capacity < 0 || double.IsNaN(capacity) || double.IsInfinity(capacity)) errors.Add("Required capacity cannot be negative.");
        if (startDate == default) errors.Add("Expected start date is required.");
        else if (CharterRules.NormalizeDate(startDate) < DateTime.UtcNow.Date) errors.Add("Expected start date can't be in the past.");
        if (extra is { Length: > 2000 }) errors.Add("Additional requirements are too long (2000 characters max).");

        if (errors.Count > 0) throw new CharterException(string.Join(" ", errors));
    }

    private async Task<PagedResult<CharterRequestDto>> PageAsync(
        IQueryable<CharterRequest> query, int page, int perPage, CancellationToken ct, bool includeClient = true)
    {
        var paged = await PagedResult<CharterRequest>.FromQueryAsync(query.OrderByDescending(r => r.Created), page, perPage, ct);
        var dtos = await MapAsync(paged.Items.ToList(), false, ct, includeClient);
        return new PagedResult<CharterRequestDto>
        {
            Page = paged.Page, PerPage = paged.PerPage, TotalItems = paged.TotalItems, TotalPages = paged.TotalPages, Items = dtos,
        };
    }

    private async Task<List<CharterRequestDto>> MapAsync(
        IReadOnlyCollection<CharterRequest> requests, bool withMatches, CancellationToken ct, bool includeClient = true)
    {
        var ids = requests.Select(r => r.Id).ToList();
        var clientIds = requests.Select(r => r.ClientUserId).Distinct().ToList();

        var clients = includeClient
            ? await _db.Users.AsNoTracking().Where(u => clientIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, ct)
            : [];
        var quoteCounts = await _db.CharterQuotations.AsNoTracking().Where(q => ids.Contains(q.CharterRequestId))
            .GroupBy(q => q.CharterRequestId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);

        var list = requests.Select(r => new CharterRequestDto
        {
            Id = r.Id,
            ReferenceNumber = r.ReferenceNumber,
            ClientUserId = r.ClientUserId,
            ClientName = clients.GetValueOrDefault(r.ClientUserId)?.DisplayName,
            ClientEmail = clients.GetValueOrDefault(r.ClientUserId)?.Email,
            Client = CharterMapper.ClientProfile(clients.GetValueOrDefault(r.ClientUserId)),
            Area = r.Area,
            VesselType = r.VesselType,
            DurationDays = r.DurationDays,
            RequiredCapacity = r.RequiredCapacity,
            StartDate = r.StartDate,
            EndDate = r.EndDate,
            AdditionalRequirements = r.AdditionalRequirements,
            Status = r.Status,
            SubmittedAt = r.SubmittedAt,
            MatchedAt = r.MatchedAt,
            Created = r.Created,
            QuotationCount = quoteCounts.GetValueOrDefault(r.Id),
        }).ToList();

        if (withMatches)
        {
            foreach (var dto in list)
            {
                var request = requests.First(r => r.Id == dto.Id);
                var rows = await _db.CharterMatchResults.AsNoTracking().Where(m => m.CharterRequestId == dto.Id).OrderBy(m => m.Rank).ToListAsync(ct);
                dto.Matches = await MapMatchesAsync(rows, request, ct);
            }
        }

        return list;
    }

    private async Task<IReadOnlyList<CharterMatchDto>> MapMatchesAsync(
        IReadOnlyCollection<CharterMatchResult> rows, CharterRequest? request, CancellationToken ct)
    {
        if (rows.Count == 0) return [];

        var vesselIds = rows.Select(m => m.VesselId).Distinct().ToList();
        var vessels = await _db.Vessels.AsNoTracking().Where(v => vesselIds.Contains(v.Id)).ToListAsync(ct);
        var dtos = await _vessels.MapAsync(vessels, request?.StartDate, request?.EndDate, ct);

        var requestIds = rows.Select(m => m.CharterRequestId).Distinct().ToList();
        var references = await _db.CharterRequests.AsNoTracking().Where(r => requestIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, r => r.ReferenceNumber, ct);

        return rows.OrderBy(m => m.Rank).Select(m => new CharterMatchDto
        {
            Id = m.Id,
            CharterRequestId = m.CharterRequestId,
            RequestReference = references.GetValueOrDefault(m.CharterRequestId),
            Rank = m.Rank,
            Label = m.Rank == 1 ? "Best Match" : "Alternative",
            Score = m.Score,
            Explanation = m.Explanation,
            Breakdown = string.IsNullOrEmpty(m.ScoreBreakdown)
                ? new Dictionary<string, decimal>()
                : JsonSerializer.Deserialize<Dictionary<string, decimal>>(m.ScoreBreakdown) ?? new(),
            Vessel = dtos.FirstOrDefault(d => d.Id == m.VesselId),
            Costs = new CostBreakdownDto
            {
                DailyRate = m.DailyRate,
                DurationDays = m.DurationDays,
                TotalRentalCost = m.TotalRentalCost,
                MobilizationCost = m.MobilizationCost,
                DemobilizationCost = m.DemobilizationCost,
                EstimatedTotalCost = m.EstimatedTotalCost,
                Currency = m.Currency,
            },
        }).ToList();
    }
}
