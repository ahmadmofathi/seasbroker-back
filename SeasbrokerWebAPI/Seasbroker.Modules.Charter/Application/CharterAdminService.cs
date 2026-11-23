using Microsoft.EntityFrameworkCore;
using Seasbroker.Infrastructure.Persistence;
using Seasbroker.Infrastructure.Persistence.Entities;

namespace Seasbroker.Modules.Charter.Application;

public interface ICharterAdminService
{
    Task<CharterStatsDto> GetStatsAsync(CancellationToken ct);
    Task<PagedResult<CompanyDto>> ListCompaniesAsync(string? approvalStatus, string? search, int page, int perPage, CancellationToken ct);
    Task<CompanyDto> GetCompanyAsync(Guid id, CancellationToken ct);
    Task<CompanyDto> SetCompanyApprovalAsync(Guid id, bool approve, string? reason, CancellationToken ct);
    Task<PagedResult<CharterVesselDto>> ListVesselsAsync(string? approvalStatus, string? status, Guid? companyId, string? search, int page, int perPage, CancellationToken ct);
    Task<CharterVesselDto> GetVesselAsync(Guid id, CancellationToken ct);
    Task<CharterVesselDto> SetVesselApprovalAsync(Guid id, bool approve, CancellationToken ct);
    Task<CharterVesselDto> SetVesselStatusAsync(Guid id, string statusLabel, CancellationToken ct);

    // Company self-service
    Task<CompanyDto> GetOwnCompanyAsync(Company company, CancellationToken ct);
    Task<CompanyDto> UpdateOwnCompanyAsync(Company company, UpdateCompanyRequest request, CancellationToken ct);
    Task<CharterConfigDto> GetConfigAsync(CancellationToken ct);
}

public class CharterAdminService : ICharterAdminService
{
    private readonly SeasbrokerDbContext _db;
    private readonly ICharterSettings _settings;
    private readonly ICharterVesselService _vessels;
    private readonly ICharterNotifier _notifier;

    public CharterAdminService(SeasbrokerDbContext db, ICharterSettings settings, ICharterVesselService vessels, ICharterNotifier notifier)
    {
        _db = db;
        _settings = settings;
        _vessels = vessels;
        _notifier = notifier;
    }

    public async Task<CharterStatsDto> GetStatsAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var today = now.Date;
        var charterVessels = _db.Vessels.AsNoTracking().Where(v => v.CompanyId != null);

        // A vessel is "Busy" if manually set Busy or it has a booking running today. Future bookings don't make it Busy.
        var busyToday = _db.CharterBookings.Where(b => CharterBookingStatus.Blocking.Contains(b.Status)
                                                      && b.StartDate <= today && b.EndDate > today)
            .Select(b => b.VesselId);

        var approved = charterVessels.Where(v => v.ApprovalStatus == ApprovalState.Approved);
        var statusCounts = await charterVessels.GroupBy(v => v.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        int Count(string s) => statusCounts.FirstOrDefault(x => x.Key == s)?.Count ?? 0;

        var busyFromBookings = await approved.CountAsync(v => v.Status == VesselStatus.Active && busyToday.Contains(v.Id), ct);

        var requestsByStatus = await _db.CharterRequests.AsNoTracking().GroupBy(r => r.Status)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var bookingsByStatus = await _db.CharterBookings.AsNoTracking().GroupBy(b => b.Status)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);

        var activeRequests = requestsByStatus
            .Where(kv => kv.Key is not (CharterRequestStatus.Draft or CharterRequestStatus.Accepted or CharterRequestStatus.Rejected
                or CharterRequestStatus.Cancelled or CharterRequestStatus.Completed))
            .Sum(kv => kv.Value);

        var bookedValue = await _db.CharterBookings.AsNoTracking()
            .Where(b => b.Status != CharterBookingStatus.Cancelled)
            .SumAsync(b => (decimal?)b.EstimatedTotalCost, ct) ?? 0m;

        return new CharterStatsDto
        {
            TotalVessels = await charterVessels.CountAsync(ct),
            AvailableVessels = Math.Max(0, await approved.CountAsync(v => v.Status == VesselStatus.Active, ct) - busyFromBookings),
            BusyVessels = Count(VesselStatus.Busy) + busyFromBookings,
            UnderMaintenanceVessels = Count(VesselStatus.Maintenance),
            InactiveVessels = Count(VesselStatus.Inactive),
            PendingVesselApprovals = await charterVessels.CountAsync(v => v.ApprovalStatus == ApprovalState.Pending, ct),
            PendingCompanyApprovals = await _db.Companies.CountAsync(c => c.ApprovalStatus == ApprovalState.Pending, ct),
            ActiveRequests = activeRequests,
            PendingQuotations = await _db.CharterQuotations.CountAsync(
                q => q.Status == CharterQuotationStatus.Requested
                     || (q.Status == CharterQuotationStatus.Submitted && (q.ValidUntil == null || q.ValidUntil >= now)), ct),
            ConfirmedBookings = bookingsByStatus.GetValueOrDefault(CharterBookingStatus.Confirmed)
                                + bookingsByStatus.GetValueOrDefault(CharterBookingStatus.InProgress),
            CompletedCharters = bookingsByStatus.GetValueOrDefault(CharterBookingStatus.Completed),
            TotalBookedValue = bookedValue,
            Currency = await _settings.GetCurrencyAsync(ct),
            RequestsByStatus = requestsByStatus,
            BookingsByStatus = bookingsByStatus,
        };
    }

    // ---- companies -----------------------------------------------------------------------------------

    public async Task<PagedResult<CompanyDto>> ListCompaniesAsync(string? approvalStatus, string? search, int page, int perPage, CancellationToken ct)
    {
        var query = _db.Companies.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(approvalStatus)) query = query.Where(c => c.ApprovalStatus == approvalStatus);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(c => c.Name.Contains(s) || c.ContactEmail.Contains(s));
        }

        var paged = await PagedResult<Company>.FromQueryAsync(query.OrderByDescending(c => c.Created), page, perPage, ct);
        var counts = await VesselCountsAsync(paged.Items.Select(c => c.Id).ToList(), ct);
        return paged.Map(c => ToDto(c, counts.GetValueOrDefault(c.Id)));
    }

    public async Task<CompanyDto> GetCompanyAsync(Guid id, CancellationToken ct)
    {
        var company = await _db.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct)
                      ?? throw CharterException.NotFound("The company");
        return ToDto(company, (await VesselCountsAsync([id], ct)).GetValueOrDefault(id));
    }

    public async Task<CompanyDto> SetCompanyApprovalAsync(Guid id, bool approve, string? reason, CancellationToken ct)
    {
        var company = await _db.Companies.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw CharterException.NotFound("The company");
        if (!approve && string.IsNullOrWhiteSpace(reason)) throw new CharterException("A reason is required to reject a company.");

        company.ApprovalStatus = approve ? ApprovalState.Approved : ApprovalState.Rejected;
        company.RejectionReason = approve ? null : reason!.Trim();
        await _db.SaveChangesAsync(ct);
        await _notifier.CompanyReviewedAsync(company, ct);
        return ToDto(company, (await VesselCountsAsync([id], ct)).GetValueOrDefault(id));
    }

    // ---- vessels -------------------------------------------------------------------------------------

    public async Task<PagedResult<CharterVesselDto>> ListVesselsAsync(
        string? approvalStatus, string? status, Guid? companyId, string? search, int page, int perPage, CancellationToken ct)
    {
        var query = _db.Vessels.AsNoTracking().Where(v => v.CompanyId != null);
        if (!string.IsNullOrWhiteSpace(approvalStatus)) query = query.Where(v => v.ApprovalStatus == approvalStatus);
        var stored = VesselStatusLabels.ToStored(status);
        if (stored is not null) query = query.Where(v => v.Status == stored);
        if (companyId is not null) query = query.Where(v => v.CompanyId == companyId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(v => v.Name.Contains(s) || (v.ImoNumber != null && v.ImoNumber.Contains(s)));
        }

        var paged = await PagedResult<Vessel>.FromQueryAsync(query.OrderByDescending(v => v.Created), page, perPage, ct);
        return new PagedResult<CharterVesselDto>
        {
            Page = paged.Page, PerPage = paged.PerPage, TotalItems = paged.TotalItems, TotalPages = paged.TotalPages,
            Items = await _vessels.MapAsync(paged.Items.ToList(), DateTime.UtcNow.Date, DateTime.UtcNow.Date.AddDays(1), ct),
        };
    }

    public async Task<CharterVesselDto> GetVesselAsync(Guid id, CancellationToken ct)
    {
        var vessel = await _db.Vessels.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id && v.CompanyId != null, ct)
                     ?? throw CharterException.NotFound("The vessel");
        return (await _vessels.MapAsync([vessel], null, null, ct))[0];
    }

    public async Task<CharterVesselDto> SetVesselApprovalAsync(Guid id, bool approve, CancellationToken ct)
    {
        var vessel = await _db.Vessels.FirstOrDefaultAsync(v => v.Id == id && v.CompanyId != null, ct)
                     ?? throw CharterException.NotFound("The vessel");
        if (approve && !await _db.Companies.AnyAsync(c => c.Id == vessel.CompanyId && c.ApprovalStatus == ApprovalState.Approved, ct))
            throw CharterException.Conflict("Approve the vessel's company first. A vessel can't be published before its company is approved.");
        vessel.ApprovalStatus = approve ? ApprovalState.Approved : ApprovalState.Rejected;
        await _db.SaveChangesAsync(ct);
        await _notifier.VesselReviewedAsync(vessel, ct);
        return (await _vessels.MapAsync([vessel], null, null, ct))[0];
    }

    public async Task<CharterVesselDto> SetVesselStatusAsync(Guid id, string statusLabel, CancellationToken ct)
    {
        var stored = VesselStatusLabels.ToStored(statusLabel)
                     ?? throw new CharterException($"Status must be one of: {string.Join(", ", VesselStatusLabels.All)}.");
        var vessel = await _db.Vessels.FirstOrDefaultAsync(v => v.Id == id && v.CompanyId != null, ct)
                     ?? throw CharterException.NotFound("The vessel");
        vessel.Status = stored;
        await _db.SaveChangesAsync(ct);
        return (await _vessels.MapAsync([vessel], null, null, ct))[0];
    }

    // ---- company self-service ---------------------------------------------------------------------------

    public async Task<CompanyDto> GetOwnCompanyAsync(Company company, CancellationToken ct) =>
        ToDto(company, (await VesselCountsAsync([company.Id], ct)).GetValueOrDefault(company.Id));

    public async Task<CompanyDto> UpdateOwnCompanyAsync(Company company, UpdateCompanyRequest r, CancellationToken ct)
    {
        var entity = await _db.Companies.FirstAsync(c => c.Id == company.Id, ct);
        if (r.Name is not null)
        {
            if (string.IsNullOrWhiteSpace(r.Name)) throw new CharterException("Company name can't be empty.");
            entity.Name = r.Name.Trim();
        }

        if (r.Country is not null)
        {
            var c = r.Country.Trim().ToUpperInvariant();
            if (!System.Text.RegularExpressions.Regex.IsMatch(c, "^[A-Z]{2}$")) throw new CharterException("Pick a country from the list.");
            entity.Country = c;
        }
        if (r.Phone is not null)
        {
            var p = r.Phone.Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(p, @"^\+[0-9]{7,15}$"))
                throw new CharterException("Enter a valid phone number with its country code, e.g. +201001234567.");
            entity.Phone = p;
        }
        if (r.Description is not null) entity.Description = r.Description.Trim();
        await _db.SaveChangesAsync(ct);
        return ToDto(entity, (await VesselCountsAsync([entity.Id], ct)).GetValueOrDefault(entity.Id));
    }

    public async Task<CharterConfigDto> GetConfigAsync(CancellationToken ct) => new()
    {
        Currency = await _settings.GetCurrencyAsync(ct),
        Areas = await _settings.GetAreasAsync(ct),
        VesselTypes = CharterVesselTypes.Concrete,
        SpecFields = CharterSpecs.ByType,
        DocumentTypes = CharterDocumentTypes.All,
        VesselStatuses = VesselStatusLabels.All,
        CancellationRules = await _settings.GetCancellationRulesAsync(ct),
    };

    private async Task<Dictionary<Guid, int>> VesselCountsAsync(List<Guid> companyIds, CancellationToken ct) =>
        await _db.Vessels.AsNoTracking().Where(v => v.CompanyId != null && companyIds.Contains(v.CompanyId.Value))
            .GroupBy(v => v.CompanyId!.Value).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);

    private static CompanyDto ToDto(Company c, int vesselCount) => new()
    {
        Id = c.Id,
        Name = c.Name,
        ContactEmail = c.ContactEmail,
        Phone = c.Phone,
        Country = c.Country,
        Description = c.Description,
        ApprovalStatus = c.ApprovalStatus,
        RejectionReason = c.RejectionReason,
        VesselCount = vesselCount,
        Created = c.Created,
    };
}
