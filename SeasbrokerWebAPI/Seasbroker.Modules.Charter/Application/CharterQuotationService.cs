using Microsoft.EntityFrameworkCore;
using Seasbroker.Infrastructure.Persistence;
using Seasbroker.Infrastructure.Persistence.Entities;

namespace Seasbroker.Modules.Charter.Application;

public interface ICharterQuotationService
{
    // client
    Task<CharterQuotationDto> RequestAsync(Guid clientId, Guid requestId, Guid matchResultId, CancellationToken ct);
    Task<IReadOnlyList<CharterQuotationDto>> ListForRequestAsync(Guid clientId, Guid requestId, CancellationToken ct);
    Task<CharterQuotationDto> GetForClientAsync(Guid clientId, Guid quotationId, CancellationToken ct);
    Task<CharterBookingDto> AcceptAsync(Guid clientId, Guid quotationId, CancellationToken ct);
    Task<CharterQuotationDto> RejectAsync(Guid clientId, Guid quotationId, string? reason, CancellationToken ct);
    Task<CharterQuotationDto> CounterAsync(Guid clientId, Guid quotationId, CounterOfferRequest request, CancellationToken ct);

    // company
    Task<PagedResult<CharterQuotationDto>> ListForCompanyAsync(Company company, string? status, int page, int perPage, CancellationToken ct);
    Task<CharterQuotationDto> GetForCompanyAsync(Company company, Guid quotationId, CancellationToken ct);
    Task<CharterQuotationDto> SubmitAsync(Company company, Guid quotationId, SubmitQuotationRequest request, CancellationToken ct);
    Task<CharterQuotationDto> DeclineAsync(Company company, Guid quotationId, string? reason, CancellationToken ct);

    // admin
    Task<PagedResult<CharterQuotationDto>> ListAllAsync(string? status, Guid? companyId, Guid? requestId, int page, int perPage, CancellationToken ct);
}

public class CharterQuotationService : ICharterQuotationService
{
    private readonly SeasbrokerDbContext _db;
    private readonly ICharterSettings _settings;
    private readonly ICharterVesselService _vessels;
    private readonly CharterMapper _mapper;
    private readonly ICharterNotifier _notifier;

    public CharterQuotationService(
        SeasbrokerDbContext db,
        ICharterSettings settings,
        ICharterVesselService vessels,
        CharterMapper mapper,
        ICharterNotifier notifier)
    {
        _db = db;
        _settings = settings;
        _vessels = vessels;
        _mapper = mapper;
        _notifier = notifier;
    }

    // ---- client ---------------------------------------------------------------------------------------

    public async Task<CharterQuotationDto> RequestAsync(Guid clientId, Guid requestId, Guid matchResultId, CancellationToken ct)
    {
        var request = await _db.CharterRequests.FirstOrDefaultAsync(r => r.Id == requestId && r.ClientUserId == clientId, ct)
                      ?? throw CharterException.NotFound("The charter request");
        if (!CharterRequestStatus.Open.Contains(request.Status))
            throw CharterException.Conflict($"Quotations can't be requested for a {request.Status} request.");

        var match = await _db.CharterMatchResults.FirstOrDefaultAsync(m => m.Id == matchResultId && m.CharterRequestId == requestId, ct)
                    ?? throw CharterException.NotFound("The matching result");
        if (await _db.Companies.AnyAsync(c => c.Id == match.CompanyId && c.OwnerUserId == clientId, ct))
            throw CharterException.Conflict("This vessel is yours, so you can't request a quotation for it.");

        if (await _db.CharterQuotations.AnyAsync(
                q => q.CharterRequestId == requestId && q.VesselId == match.VesselId
                     && (CharterQuotationStatus.Open.Contains(q.Status) || q.Status == CharterQuotationStatus.Accepted), ct))
            throw CharterException.Conflict("A quotation has already been requested for this vessel.");

        // The recommendation may be stale: the vessel could have been booked since.
        var vessel = await _db.Vessels.AsNoTracking().FirstAsync(v => v.Id == match.VesselId, ct);
        var reasons = await _vessels.UnavailableReasonsAsync([vessel], request.StartDate, request.EndDate, ct);
        if (reasons[vessel.Id] is { } why)
            throw CharterException.Conflict($"This vessel is no longer available for the requested dates ({why}). Re-run matching.");

        var quotation = new CharterQuotation
        {
            CharterRequestId = requestId,
            VesselId = match.VesselId,
            CompanyId = match.CompanyId,
            MatchResultId = match.Id,
            Status = CharterQuotationStatus.Requested,
            // Indicative figures from the match; the company confirms or changes them when it quotes.
            DailyRate = match.DailyRate,
            DurationDays = match.DurationDays,
            TotalRentalCost = match.TotalRentalCost,
            MobilizationCost = match.MobilizationCost,
            DemobilizationCost = match.DemobilizationCost,
            EstimatedTotalCost = match.EstimatedTotalCost,
            Currency = match.Currency,
        };
        _db.CharterQuotations.Add(quotation);
        // An already-submitted quotation for another vessel keeps the request at "QuotationSent".
        if (request.Status == CharterRequestStatus.Matched) request.Status = CharterRequestStatus.QuotationRequested;
        await _db.SaveChangesAsync(ct);

        await _notifier.QuotationRequestedAsync(quotation, request, ct);
        return (await _mapper.MapQuotationsAsync([quotation], ct))[0];
    }

    public async Task<IReadOnlyList<CharterQuotationDto>> ListForRequestAsync(Guid clientId, Guid requestId, CancellationToken ct)
    {
        if (!await _db.CharterRequests.AnyAsync(r => r.Id == requestId && r.ClientUserId == clientId, ct))
            throw CharterException.NotFound("The charter request");

        var rows = await _db.CharterQuotations.AsNoTracking().Where(q => q.CharterRequestId == requestId)
            .OrderBy(q => q.EstimatedTotalCost).ToListAsync(ct);
        return await _mapper.MapQuotationsAsync(rows, ct);
    }

    public async Task<CharterQuotationDto> GetForClientAsync(Guid clientId, Guid quotationId, CancellationToken ct)
    {
        var q = await _db.CharterQuotations.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == quotationId
                        && _db.CharterRequests.Any(r => r.Id == x.CharterRequestId && r.ClientUserId == clientId), ct)
                ?? throw CharterException.NotFound("The quotation");
        return (await _mapper.MapQuotationsAsync([q], ct))[0];
    }

    public async Task<CharterBookingDto> AcceptAsync(Guid clientId, Guid quotationId, CancellationToken ct)
    {
        var (booking, quotation, request) = await _mapper.SerializableAsync(async () =>
        {
            var q = await _db.CharterQuotations.FirstOrDefaultAsync(
                        x => x.Id == quotationId
                             && _db.CharterRequests.Any(r => r.Id == x.CharterRequestId && r.ClientUserId == clientId), ct)
                    ?? throw CharterException.NotFound("The quotation");
            var r = await _db.CharterRequests.FirstAsync(x => x.Id == q.CharterRequestId, ct);

            if (CharterMapper.EffectiveStatus(q, DateTime.UtcNow) == CharterQuotationStatus.Expired)
                throw CharterException.Conflict("This quotation has expired. Ask the company for a new one.");
            if (q.Status != CharterQuotationStatus.Submitted)
                throw CharterException.Conflict($"A {q.Status} quotation can't be accepted.");
            if (!CharterRequestStatus.Open.Contains(r.Status))
                throw CharterException.Conflict($"A {r.Status} request can't accept a quotation.");

            // Authoritative availability check, inside the serializable transaction: this is what prevents double booking.
            var vessel = await _db.Vessels.AsNoTracking().FirstAsync(v => v.Id == q.VesselId, ct);
            var reasons = await _vessels.UnavailableReasonsAsync([vessel], r.StartDate, r.EndDate, ct);
            if (reasons[vessel.Id] is { } why)
                throw CharterException.Conflict($"The vessel is no longer available for these dates ({why}).");

            var now = DateTime.UtcNow;
            q.Status = CharterQuotationStatus.Accepted;
            q.RespondedAt = now;
            r.Status = CharterRequestStatus.Accepted;

            var others = await _db.CharterQuotations
                .Where(x => x.CharterRequestId == r.Id && x.Id != q.Id && CharterQuotationStatus.Open.Contains(x.Status))
                .ToListAsync(ct);
            foreach (var o in others) { o.Status = CharterQuotationStatus.Withdrawn; o.RespondedAt = now; }

            var b = new CharterBooking
            {
                ReferenceNumber = CharterRules.NewReference("BK", now),
                CharterRequestId = r.Id,
                QuotationId = q.Id,
                VesselId = q.VesselId,
                CompanyId = q.CompanyId,
                ClientUserId = clientId,
                StartDate = r.StartDate,
                EndDate = r.EndDate,
                Status = CharterBookingStatus.PendingConfirmation,
                EstimatedTotalCost = q.EstimatedTotalCost,
                Currency = q.Currency,
            };
            _db.CharterBookings.Add(b);
            await _db.SaveChangesAsync(ct);
            return (b, q, r);
        }, ct);

        await _notifier.QuotationDecisionAsync(quotation, request, accepted: true, ct);
        return (await _mapper.MapBookingsAsync([booking], ct))[0];
    }

    public async Task<CharterQuotationDto> RejectAsync(Guid clientId, Guid quotationId, string? reason, CancellationToken ct)
    {
        var q = await _db.CharterQuotations.FirstOrDefaultAsync(
                    x => x.Id == quotationId
                         && _db.CharterRequests.Any(r => r.Id == x.CharterRequestId && r.ClientUserId == clientId), ct)
                ?? throw CharterException.NotFound("The quotation");
        if (q.Status != CharterQuotationStatus.Submitted)
            throw CharterException.Conflict($"A {q.Status} quotation can't be rejected.");

        q.Status = CharterQuotationStatus.Rejected;
        q.RespondedAt = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(reason)) q.Notes = Append(q.Notes, $"Client: {reason.Trim()}");

        var request = await _db.CharterRequests.FirstAsync(r => r.Id == q.CharterRequestId, ct);
        await ReopenIfNothingOpenAsync(request, q.Id, ct);
        await _db.SaveChangesAsync(ct);

        await _notifier.QuotationDecisionAsync(q, request, accepted: false, ct);
        return (await _mapper.MapQuotationsAsync([q], ct))[0];
    }

    /// <summary>
    /// The client answers a quotation with their own price. The quotation goes back to the company, which can
    /// quote again (at that price or another) or decline; nothing is booked until the client accepts a quotation.
    /// </summary>
    public async Task<CharterQuotationDto> CounterAsync(Guid clientId, Guid quotationId, CounterOfferRequest r, CancellationToken ct)
    {
        var q = await _db.CharterQuotations.FirstOrDefaultAsync(
                    x => x.Id == quotationId
                         && _db.CharterRequests.Any(c => c.Id == x.CharterRequestId && c.ClientUserId == clientId), ct)
                ?? throw CharterException.NotFound("The quotation");
        if (CharterMapper.EffectiveStatus(q, DateTime.UtcNow) == CharterQuotationStatus.Expired)
            throw CharterException.Conflict("This quotation has expired. Ask the company for a new one.");
        if (q.Status != CharterQuotationStatus.Submitted)
            throw CharterException.Conflict($"A {q.Status} quotation can't be countered.");

        var errors = new List<string>();
        if (r.DailyRate <= 0) errors.Add("Daily rate must be greater than zero.");
        if (r.MobilizationCost < 0) errors.Add("Mobilization cost cannot be negative.");
        if (r.DemobilizationCost < 0) errors.Add("Demobilization cost cannot be negative.");
        if (r.Notes is { Length: > 2000 }) errors.Add("Notes are too long (2000 characters max).");
        if (errors.Count > 0) throw new CharterException(string.Join(" ", errors));

        var request = await _db.CharterRequests.FirstAsync(x => x.Id == q.CharterRequestId, ct);
        if (!CharterRequestStatus.Open.Contains(request.Status))
            throw CharterException.Conflict($"A {request.Status} request can't be negotiated.");

        var (_, total) = CharterRules.ComputeCosts(r.DailyRate, q.DurationDays, r.MobilizationCost, r.DemobilizationCost);
        if (total == q.EstimatedTotalCost)
            throw new CharterException("Your offer is the same as the quotation. Accept it, or enter a different price.");

        q.CounterDailyRate = r.DailyRate;
        q.CounterMobilizationCost = r.MobilizationCost;
        q.CounterDemobilizationCost = r.DemobilizationCost;
        q.CounterTotalCost = total;
        q.CounterNotes = string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim();
        q.CounteredAt = DateTime.UtcNow;
        q.Status = CharterQuotationStatus.Requested;
        q.ValidUntil = null;

        var otherQuote = await _db.CharterQuotations.AnyAsync(
            x => x.CharterRequestId == request.Id && x.Id != q.Id && x.Status == CharterQuotationStatus.Submitted, ct);
        request.Status = otherQuote ? CharterRequestStatus.QuotationSent : CharterRequestStatus.QuotationRequested;
        await _db.SaveChangesAsync(ct);

        await _notifier.CounterOfferAsync(q, request, ct);
        return (await _mapper.MapQuotationsAsync([q], ct))[0];
    }

    // ---- company ------------------------------------------------------------------------------------------

    public async Task<PagedResult<CharterQuotationDto>> ListForCompanyAsync(
        Company company, string? status, int page, int perPage, CancellationToken ct) =>
        await ListAsync(_db.CharterQuotations.AsNoTracking().Where(q => q.CompanyId == company.Id), status, page, perPage, ct);

    public async Task<CharterQuotationDto> GetForCompanyAsync(Company company, Guid quotationId, CancellationToken ct)
    {
        var q = await _db.CharterQuotations.AsNoTracking().FirstOrDefaultAsync(x => x.Id == quotationId && x.CompanyId == company.Id, ct)
                ?? throw CharterException.NotFound("The quotation");
        return (await _mapper.MapQuotationsAsync([q], ct))[0];
    }

    public async Task<CharterQuotationDto> SubmitAsync(Company company, Guid quotationId, SubmitQuotationRequest r, CancellationToken ct)
    {
        var q = await _db.CharterQuotations.FirstOrDefaultAsync(x => x.Id == quotationId && x.CompanyId == company.Id, ct)
                ?? throw CharterException.NotFound("The quotation");
        if (q.Status != CharterQuotationStatus.Requested)
            throw CharterException.Conflict($"A {q.Status} quotation can't be submitted.");

        var errors = new List<string>();
        if (r.DailyRate <= 0) errors.Add("Daily rate must be greater than zero.");
        if (r.MobilizationCost < 0) errors.Add("Mobilization cost cannot be negative.");
        if (r.DemobilizationCost < 0) errors.Add("Demobilization cost cannot be negative.");
        var validityDays = r.ValidityDays ?? await _settings.GetQuotationValidityDaysAsync(ct);
        if (validityDays is < 1 or > 90) errors.Add("Validity must be between 1 and 90 days.");
        if (r.Notes is { Length: > 2000 }) errors.Add("Notes are too long (2000 characters max).");
        if (errors.Count > 0) throw new CharterException(string.Join(" ", errors));

        var request = await _db.CharterRequests.FirstAsync(x => x.Id == q.CharterRequestId, ct);
        if (!CharterRequestStatus.Open.Contains(request.Status))
            throw CharterException.Conflict("The client's request is no longer open.");

        var now = DateTime.UtcNow;
        var (rental, total) = CharterRules.ComputeCosts(r.DailyRate, q.DurationDays, r.MobilizationCost, r.DemobilizationCost);
        q.DailyRate = r.DailyRate;
        q.MobilizationCost = r.MobilizationCost;
        q.DemobilizationCost = r.DemobilizationCost;
        q.TotalRentalCost = rental;
        q.EstimatedTotalCost = total;
        q.Currency = await _settings.GetCurrencyAsync(ct);
        q.ValidUntil = now.AddDays(validityDays);
        q.Notes = string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim();
        q.Status = CharterQuotationStatus.Submitted;
        q.SubmittedAt = now;
        request.Status = CharterRequestStatus.QuotationSent; // only now has the owner actually replied
        await _db.SaveChangesAsync(ct);

        await _notifier.QuotationSubmittedAsync(q, request, ct);
        return (await _mapper.MapQuotationsAsync([q], ct))[0];
    }

    public async Task<CharterQuotationDto> DeclineAsync(Company company, Guid quotationId, string? reason, CancellationToken ct)
    {
        var q = await _db.CharterQuotations.FirstOrDefaultAsync(x => x.Id == quotationId && x.CompanyId == company.Id, ct)
                ?? throw CharterException.NotFound("The quotation");
        if (!CharterQuotationStatus.Open.Contains(q.Status))
            throw CharterException.Conflict($"A {q.Status} quotation can't be declined.");

        q.Status = CharterQuotationStatus.Declined;
        q.RespondedAt = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(reason)) q.Notes = Append(q.Notes, $"Company: {reason.Trim()}");

        var request = await _db.CharterRequests.FirstAsync(r => r.Id == q.CharterRequestId, ct);
        await ReopenIfNothingOpenAsync(request, q.Id, ct);
        await _db.SaveChangesAsync(ct);

        await _notifier.QuotationDeclinedAsync(q, request, ct);
        return (await _mapper.MapQuotationsAsync([q], ct))[0];
    }

    // ---- admin ----------------------------------------------------------------------------------------------

    public async Task<PagedResult<CharterQuotationDto>> ListAllAsync(
        string? status, Guid? companyId, Guid? requestId, int page, int perPage, CancellationToken ct)
    {
        var query = _db.CharterQuotations.AsNoTracking().AsQueryable();
        if (companyId is not null) query = query.Where(q => q.CompanyId == companyId);
        if (requestId is not null) query = query.Where(q => q.CharterRequestId == requestId);
        return await ListAsync(query, status, page, perPage, ct);
    }

    // ---- internals -------------------------------------------------------------------------------------------

    private async Task<PagedResult<CharterQuotationDto>> ListAsync(
        IQueryable<CharterQuotation> query, string? status, int page, int perPage, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        if (status == CharterQuotationStatus.Expired)
            query = query.Where(q => q.Status == CharterQuotationStatus.Submitted && q.ValidUntil < now);
        else if (status == CharterQuotationStatus.Submitted)
            query = query.Where(q => q.Status == CharterQuotationStatus.Submitted && (q.ValidUntil == null || q.ValidUntil >= now));
        else if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(q => q.Status == status);

        var paged = await PagedResult<CharterQuotation>.FromQueryAsync(query.OrderByDescending(q => q.Created), page, perPage, ct);
        return new PagedResult<CharterQuotationDto>
        {
            Page = paged.Page, PerPage = paged.PerPage, TotalItems = paged.TotalItems, TotalPages = paged.TotalPages,
            Items = await _mapper.MapQuotationsAsync(paged.Items.ToList(), ct),
        };
    }

    /// <summary>Re-derives the request status from what is still open: a submitted quotation, a pending ask, or neither.</summary>
    private async Task ReopenIfNothingOpenAsync(CharterRequest request, Guid closingQuotationId, CancellationToken ct)
    {
        if (request.Status is not (CharterRequestStatus.QuotationRequested or CharterRequestStatus.QuotationSent)) return;
        var open = await _db.CharterQuotations.Where(
                x => x.CharterRequestId == request.Id && x.Id != closingQuotationId && CharterQuotationStatus.Open.Contains(x.Status))
            .Select(x => x.Status).ToListAsync(ct);
        request.Status = open.Contains(CharterQuotationStatus.Submitted) ? CharterRequestStatus.QuotationSent
            : open.Count > 0 ? CharterRequestStatus.QuotationRequested
            : CharterRequestStatus.Matched;
    }

    private static string Append(string? existing, string line) =>
        string.IsNullOrEmpty(existing) ? line : $"{existing}\n{line}";
}
