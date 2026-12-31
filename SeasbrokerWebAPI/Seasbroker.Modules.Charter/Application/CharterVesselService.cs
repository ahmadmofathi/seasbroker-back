using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Seasbroker.Infrastructure.Persistence;
using Seasbroker.Infrastructure.Persistence.Entities;
using Seasbroker.Modules.Forms.Application.Services;

namespace Seasbroker.Modules.Charter.Application;

public record VesselSearch(
    string? Area,
    string? VesselType,
    double? MinCapacity,
    DateTime? StartDate,
    int? DurationDays,
    Guid? CompanyId,
    string? Status,
    int Page,
    int PerPage,
    string? Query = null,
    IReadOnlyDictionary<string, string>? Specs = null);

public interface ICharterVesselService
{
    Task<PagedResult<CharterVesselDto>> SearchPublicAsync(VesselSearch search, CancellationToken ct);
    Task<CharterVesselDto> GetPublicAsync(Guid id, DateTime? start, int? days, CancellationToken ct);
    Task<PagedResult<CharterVesselDto>> ListForCompanyAsync(Company company, int page, int perPage, CancellationToken ct);
    /// <summary>The company's own vessel in any approval state; other companies' vessels are NotFound.</summary>
    Task<CharterVesselDto> GetForCompanyAsync(Company company, Guid id, CancellationToken ct);
    Task<CharterVesselDto> CreateAsync(Company company, SaveVesselRequest request, CancellationToken ct);
    Task<CharterVesselDto> UpdateAsync(Company company, Guid id, SaveVesselRequest request, CancellationToken ct);
    Task DeactivateAsync(Company company, Guid id, CancellationToken ct);
    Task<CharterVesselDto> AddImageAsync(Company company, Guid id, IFormFile file, CancellationToken ct);
    Task RemoveImageAsync(Company company, Guid id, Guid imageId, CancellationToken ct);
    Task<(Stream Stream, string ContentType)> OpenImageAsync(Guid vesselId, Guid imageId, CancellationToken ct);
    Task<CharterVesselDto> AddDocumentAsync(Company company, Guid id, string? docType, DateTime expiresOn, IFormFile file, CancellationToken ct);
    Task RemoveDocumentAsync(Company company, Guid id, Guid documentId, CancellationToken ct);
    /// <summary>Opens a document for its owner (companyId) or any admin (companyId null).</summary>
    Task<(Stream Stream, string FileName)> OpenDocumentAsync(Guid? companyId, Guid vesselId, Guid documentId, CancellationToken ct);
    Task<IReadOnlyList<AvailabilityWindowDto>> ListWindowsAsync(Company company, Guid id, CancellationToken ct);
    Task<AvailabilityWindowDto> AddWindowAsync(Company company, Guid id, SaveAvailabilityRequest request, CancellationToken ct);
    Task RemoveWindowAsync(Company company, Guid id, Guid windowId, CancellationToken ct);

    /// <summary>Maps vessels to DTOs; when a range is given, AvailabilityStatus reflects it.</summary>
    Task<List<CharterVesselDto>> MapAsync(IReadOnlyCollection<Vessel> vessels, DateTime? start, DateTime? end, CancellationToken ct);

    /// <summary>Reason each vessel can't be chartered for the range (null = available).</summary>
    Task<Dictionary<Guid, string?>> UnavailableReasonsAsync(IReadOnlyCollection<Vessel> vessels, DateTime start, DateTime end, CancellationToken ct);
}

public class CharterVesselService : ICharterVesselService
{
    private readonly SeasbrokerDbContext _db;
    private readonly ICharterSettings _settings;
    private readonly IFileStorageService _storage;
    private readonly ICharterNotifier _notifier;

    public CharterVesselService(SeasbrokerDbContext db, ICharterSettings settings, IFileStorageService storage, ICharterNotifier notifier)
    {
        _notifier = notifier;
        _db = db;
        _settings = settings;
        _storage = storage;
    }

    // ---- public marketplace ------------------------------------------------------------------

    public async Task<PagedResult<CharterVesselDto>> SearchPublicAsync(VesselSearch s, CancellationToken ct)
    {
        var query = _db.Vessels.AsNoTracking()
            .Where(v => v.CompanyId != null
                        && v.ApprovalStatus == ApprovalState.Approved
                        && v.Status != VesselStatus.Inactive
                        && _db.Companies.Any(c => c.Id == v.CompanyId && c.ApprovalStatus == ApprovalState.Approved));

        if (!string.IsNullOrWhiteSpace(s.Area)) query = query.Where(v => v.OperatingArea == s.Area);
        if (!string.IsNullOrWhiteSpace(s.VesselType) && s.VesselType != CharterVesselTypes.Any)
            query = query.Where(v => v.VesselType == s.VesselType);
        if (s.MinCapacity is > 0) query = query.Where(v => v.Dwt >= s.MinCapacity);
        if (s.CompanyId is not null) query = query.Where(v => v.CompanyId == s.CompanyId);
        if (!string.IsNullOrWhiteSpace(s.Query))
        {
            var q = s.Query.Trim();
            query = query.Where(v => v.Name.Contains(q) || (v.ImoNumber != null && v.ImoNumber.Contains(q)));
        }
        var stored = VesselStatusLabels.ToStored(s.Status);
        if (stored is not null) query = query.Where(v => v.Status == stored);

        var page = Math.Max(1, s.Page);
        var perPage = Math.Clamp(s.PerPage, 1, CharterConstants.MaxPerPage);
        int total;
        List<Vessel> vessels;
        if (s.Specs is { Count: > 0 })
        {
            // SQL narrows to vessels that carry every requested key (keys are checked against the catalog, so they are
            // plain identifiers); the exact value comparison then runs on that small set.
            var known = CharterSpecs.ByType.Values.SelectMany(f => f).Select(f => f.Key).ToHashSet();
            foreach (var key in s.Specs.Keys.Where(known.Contains))
            {
                var needle = $"\"{key}\":";
                // Older tugs may only have kW on file, which reads as hp.
                query = key == "powerHp"
                    ? query.Where(v => v.SpecsJson != null && (v.SpecsJson.Contains(needle) || v.SpecsJson.Contains("\"powerKw\":")))
                    : query.Where(v => v.SpecsJson != null && v.SpecsJson.Contains(needle));
            }
            if (s.Specs.Keys.Any(k => !known.Contains(k))) query = query.Where(v => false);
            var all = (await query.OrderBy(v => v.Name).ToListAsync(ct))
                .Where(v => CharterSpecs.Matches(v.SpecsJson, v.VesselType, s.Specs)).ToList();
            total = all.Count;
            vessels = all.Skip((page - 1) * perPage).Take(perPage).ToList();
        }
        else
        {
            total = await query.CountAsync(ct);
            vessels = await query.OrderBy(v => v.Name).Skip((page - 1) * perPage).Take(perPage).ToListAsync(ct);
        }

        DateTime? start = null, end = null;
        if (s.StartDate is not null && s.DurationDays is > 0)
        {
            start = CharterRules.NormalizeDate(s.StartDate.Value);
            end = start.Value.AddDays(s.DurationDays.Value);
        }

        return new PagedResult<CharterVesselDto>
        {
            Page = page,
            PerPage = perPage,
            TotalItems = total,
            TotalPages = total == 0 ? 0 : (int)Math.Ceiling(total / (double)perPage),
            Items = await MapAsync(vessels, start, end, ct),
        };
    }

    public async Task<CharterVesselDto> GetPublicAsync(Guid id, DateTime? start, int? days, CancellationToken ct)
    {
        var vessel = await _db.Vessels.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id && v.CompanyId != null, ct)
                     ?? throw CharterException.NotFound("The vessel");

        var company = await _db.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == vessel.CompanyId, ct);
        if (vessel.ApprovalStatus != ApprovalState.Approved || company?.ApprovalStatus != ApprovalState.Approved)
        {
            throw CharterException.NotFound("The vessel");
        }

        DateTime? s = null, e = null;
        if (start is not null && days is > 0)
        {
            s = CharterRules.NormalizeDate(start.Value);
            e = s.Value.AddDays(days.Value);
        }

        return (await MapAsync([vessel], s, e, ct))[0];
    }

    // ---- company management --------------------------------------------------------------------

    public async Task<CharterVesselDto> GetForCompanyAsync(Company company, Guid id, CancellationToken ct)
    {
        var vessel = await _db.Vessels.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id && v.CompanyId == company.Id, ct)
                     ?? throw CharterException.NotFound("The vessel");
        return (await MapAsync([vessel], null, null, ct))[0];
    }

    public async Task<PagedResult<CharterVesselDto>> ListForCompanyAsync(Company company, int page, int perPage, CancellationToken ct)
    {
        var query = _db.Vessels.AsNoTracking().Where(v => v.CompanyId == company.Id).OrderBy(v => v.Name);
        var total = await query.CountAsync(ct);
        page = Math.Max(1, page);
        perPage = Math.Clamp(perPage, 1, CharterConstants.MaxPerPage);
        var vessels = await query.Skip((page - 1) * perPage).Take(perPage).ToListAsync(ct);

        return new PagedResult<CharterVesselDto>
        {
            Page = page,
            PerPage = perPage,
            TotalItems = total,
            TotalPages = total == 0 ? 0 : (int)Math.Ceiling(total / (double)perPage),
            Items = await MapAsync(vessels, null, null, ct),
        };
    }

    public async Task<CharterVesselDto> CreateAsync(Company company, SaveVesselRequest r, CancellationToken ct)
    {
        await ValidateAsync(r, isCreate: true, null, ct);
        await EnsureImoUniqueAsync(r.ImoNumber, null, ct);
        await EnsureMmsiUniqueAsync(r.Mmsi, null, ct);

        var vessel = new Vessel
        {
            CompanyId = company.Id,
            ApprovalStatus = ApprovalState.Pending,
            Status = VesselStatus.Active,
        };
        Apply(vessel, r);
        vessel.CurrentPort = r.CurrentPort?.Trim() is { Length: > 0 } port ? port : vessel.OperatingArea ?? string.Empty;

        _db.Vessels.Add(vessel);
        await _db.SaveChangesAsync(ct);
        return (await MapAsync([vessel], null, null, ct))[0];
    }

    public async Task<CharterVesselDto> UpdateAsync(Company company, Guid id, SaveVesselRequest r, CancellationToken ct)
    {
        var vessel = await GetOwnedAsync(company, id, ct);
        await ValidateAsync(r, isCreate: false, vessel.VesselType, ct);
        if (r.ImoNumber is not null) await EnsureImoUniqueAsync(r.ImoNumber, vessel.Id, ct);
        if (r.Mmsi is not null) await EnsureMmsiUniqueAsync(r.Mmsi, vessel.Id, ct);

        Apply(vessel, r);
        if (r.CurrentPort?.Trim() is { Length: > 0 } port) vessel.CurrentPort = port;
        else if (vessel.OperatingArea is not null && string.IsNullOrWhiteSpace(vessel.CurrentPort)) vessel.CurrentPort = vessel.OperatingArea;
        await SaveEditAsync(vessel, ListingChanged(vessel), ct);
        return (await MapAsync([vessel], null, null, ct))[0];
    }

    public async Task DeactivateAsync(Company company, Guid id, CancellationToken ct)
    {
        var vessel = await GetOwnedAsync(company, id, ct);
        var hasLiveBookings = await _db.CharterBookings.AnyAsync(
            b => b.VesselId == id && CharterBookingStatus.Blocking.Contains(b.Status), ct);
        if (hasLiveBookings)
        {
            throw CharterException.Conflict("This vessel has active bookings. Cancel or complete them before deactivating it.");
        }

        vessel.Status = VesselStatus.Inactive;
        await _db.SaveChangesAsync(ct);
    }

    public async Task<CharterVesselDto> AddImageAsync(Company company, Guid id, IFormFile file, CancellationToken ct)
    {
        var vessel = await GetOwnedAsync(company, id, ct);

        if (file.Length == 0 || file.Length > CharterConstants.MaxImageBytes)
            throw new CharterException($"Images must be between 1 byte and {CharterConstants.MaxImageBytes / 1024 / 1024} MB.");
        if (!CharterConstants.AllowedImageTypes.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
            throw new CharterException("Only JPEG, PNG and WebP images are allowed.");

        var existing = await _db.VesselImages.CountAsync(i => i.VesselId == id, ct);
        if (existing >= CharterConstants.MaxVesselImages)
            throw new CharterException($"A vessel can have at most {CharterConstants.MaxVesselImages} images.");

        var key = await _storage.SaveAsync(file, $"vessels/{id:N}", ct);
        _db.VesselImages.Add(new VesselImage
        {
            VesselId = id,
            StorageKey = key,
            ContentType = file.ContentType.ToLowerInvariant(),
            SortOrder = existing,
        });
        await SaveEditAsync(vessel, true, ct);
        return (await MapAsync([vessel], null, null, ct))[0];
    }

    public async Task RemoveImageAsync(Company company, Guid id, Guid imageId, CancellationToken ct)
    {
        var vessel = await GetOwnedAsync(company, id, ct);
        var image = await _db.VesselImages.FirstOrDefaultAsync(i => i.Id == imageId && i.VesselId == id, ct)
                    ?? throw CharterException.NotFound("The image");
        _db.VesselImages.Remove(image);
        await SaveEditAsync(vessel, true, ct);
    }

    /// <summary>
    /// Saves an owner's edit. When the listing itself changed, a vessel that was already reviewed goes back
    /// to Pending and the administrators are told, so nothing unreviewed is ever public.
    /// </summary>
    private async Task SaveEditAsync(Vessel vessel, bool listingChanged, CancellationToken ct)
    {
        var needsReview = listingChanged && vessel.ApprovalStatus != ApprovalState.Pending;
        if (needsReview) vessel.ApprovalStatus = ApprovalState.Pending;
        await _db.SaveChangesAsync(ct);
        if (needsReview) await _notifier.VesselEditedAsync(vessel, ct);
    }

    /// <summary>Availability and current port are day-to-day updates; any other change needs a review. Blank and missing are the same.</summary>
    private bool ListingChanged(Vessel vessel)
    {
        static object? Norm(object? v) => v is string s && s.Length == 0 ? null : v;
        return _db.Entry(vessel).Properties.Any(p =>
            p.Metadata.Name is not (nameof(Vessel.Status) or nameof(Vessel.CurrentPort) or nameof(Vessel.Updated))
            && !Equals(Norm(p.OriginalValue), Norm(p.CurrentValue)));
    }

    public async Task<(Stream Stream, string ContentType)> OpenImageAsync(Guid vesselId, Guid imageId, CancellationToken ct)
    {
        var image = await _db.VesselImages.AsNoTracking()
                        .FirstOrDefaultAsync(i => i.Id == imageId && i.VesselId == vesselId, ct)
                    ?? throw CharterException.NotFound("The image");
        try
        {
            return (_storage.OpenRead(image.StorageKey), image.ContentType);
        }
        catch (IOException)
        {
            throw CharterException.NotFound("The image file");
        }
    }

    public async Task<CharterVesselDto> AddDocumentAsync(
        Company company, Guid id, string? docType, DateTime expiresOn, IFormFile file, CancellationToken ct)
    {
        var vessel = await GetOwnedAsync(company, id, ct);

        if (docType is null || !CharterDocumentTypes.All.Contains(docType))
            throw new CharterException($"Document type must be one of: {string.Join(", ", CharterDocumentTypes.All)}.");
        if (expiresOn == default) throw new CharterException("The expiry date is required.");
        if (file.Length == 0 || file.Length > CharterConstants.MaxDocumentBytes)
            throw new CharterException($"Documents must be between 1 byte and {CharterConstants.MaxDocumentBytes / 1024 / 1024} MB.");
        if (!string.Equals(file.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase)
            || !file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new CharterException("Documents must be PDF files.");

        var key = await _storage.SaveAsync(file, $"vessels/{id:N}/documents", ct);
        _db.VesselDocuments.Add(new VesselDocument
        {
            VesselId = id,
            DocType = docType,
            FileName = Path.GetFileName(file.FileName),
            StorageKey = key,
            ExpiresOn = CharterRules.NormalizeDate(expiresOn),
        });
        await _db.SaveChangesAsync(ct);
        return (await MapAsync([vessel], null, null, ct))[0];
    }

    public async Task RemoveDocumentAsync(Company company, Guid id, Guid documentId, CancellationToken ct)
    {
        await GetOwnedAsync(company, id, ct);
        var doc = await _db.VesselDocuments.FirstOrDefaultAsync(d => d.Id == documentId && d.VesselId == id, ct)
                  ?? throw CharterException.NotFound("The document");
        _db.VesselDocuments.Remove(doc);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<(Stream Stream, string FileName)> OpenDocumentAsync(Guid? companyId, Guid vesselId, Guid documentId, CancellationToken ct)
    {
        var doc = await _db.VesselDocuments.AsNoTracking()
                      .FirstOrDefaultAsync(d => d.Id == documentId && d.VesselId == vesselId
                          && (companyId == null || _db.Vessels.Any(v => v.Id == vesselId && v.CompanyId == companyId)), ct)
                  ?? throw CharterException.NotFound("The document");
        try { return (_storage.OpenRead(doc.StorageKey), doc.FileName); }
        catch (IOException) { throw CharterException.NotFound("The document file"); }
    }

    public async Task<IReadOnlyList<AvailabilityWindowDto>> ListWindowsAsync(Company company, Guid id, CancellationToken ct)
    {
        await GetOwnedAsync(company, id, ct);
        return await _db.VesselAvailabilities.AsNoTracking()
            .Where(a => a.VesselId == id && a.IsActive)
            .OrderBy(a => a.AvailableFrom)
            .Select(a => new AvailabilityWindowDto { Id = a.Id, From = a.AvailableFrom, To = a.AvailableTo })
            .ToListAsync(ct);
    }

    public async Task<AvailabilityWindowDto> AddWindowAsync(Company company, Guid id, SaveAvailabilityRequest r, CancellationToken ct)
    {
        var vessel = await GetOwnedAsync(company, id, ct);
        var from = CharterRules.NormalizeDate(r.From);
        var to = CharterRules.NormalizeDate(r.To);
        if (to <= from) throw new CharterException("The end date must be after the start date.");

        var overlaps = await _db.VesselAvailabilities.AnyAsync(
            a => a.VesselId == id && a.IsActive && a.AvailableFrom < to && a.AvailableTo > from, ct);
        if (overlaps) throw CharterException.Conflict("This window overlaps an existing availability window.");

        var window = new VesselAvailability
        {
            VesselId = id,
            AvailableFrom = from,
            AvailableTo = to,
            OpenPort = vessel.OperatingArea ?? vessel.CurrentPort,
        };
        _db.VesselAvailabilities.Add(window);
        await _db.SaveChangesAsync(ct);
        return new AvailabilityWindowDto { Id = window.Id, From = from, To = to };
    }

    public async Task RemoveWindowAsync(Company company, Guid id, Guid windowId, CancellationToken ct)
    {
        await GetOwnedAsync(company, id, ct);
        var window = await _db.VesselAvailabilities.FirstOrDefaultAsync(a => a.Id == windowId && a.VesselId == id, ct)
                     ?? throw CharterException.NotFound("The availability window");
        window.IsActive = false;
        await _db.SaveChangesAsync(ct);
    }

    // ---- mapping & availability -------------------------------------------------------------------

    public async Task<Dictionary<Guid, string?>> UnavailableReasonsAsync(
        IReadOnlyCollection<Vessel> vessels, DateTime start, DateTime end, CancellationToken ct)
    {
        var vesselIds = vessels.Select(v => v.Id).ToList();
        var companyIds = vessels.Where(v => v.CompanyId != null).Select(v => v.CompanyId!.Value).Distinct().ToList();

        var companies = await _db.Companies.AsNoTracking().Where(c => companyIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        var bookings = (await _db.CharterBookings.AsNoTracking()
                .Where(b => vesselIds.Contains(b.VesselId)
                            && CharterBookingStatus.Blocking.Contains(b.Status)
                            && b.StartDate < end && b.EndDate > start)
                .Select(b => new { b.VesselId, b.StartDate, b.EndDate })
                .ToListAsync(ct))
            .ToLookup(b => b.VesselId, b => (b.StartDate, b.EndDate));
        var windows = (await _db.VesselAvailabilities.AsNoTracking()
                .Where(a => vesselIds.Contains(a.VesselId) && a.IsActive)
                .Select(a => new { a.VesselId, a.AvailableFrom, a.AvailableTo })
                .ToListAsync(ct))
            .ToLookup(a => a.VesselId, a => (a.AvailableFrom, a.AvailableTo));

        return vessels.ToDictionary(
            v => v.Id,
            v => VesselAvailabilityRules.Unavailable(
                v,
                v.CompanyId is { } cid && companies.TryGetValue(cid, out var c) ? c : null,
                start, end,
                bookings[v.Id],
                windows[v.Id].ToList()));
    }

    public async Task<List<CharterVesselDto>> MapAsync(
        IReadOnlyCollection<Vessel> vessels, DateTime? start, DateTime? end, CancellationToken ct)
    {
        if (vessels.Count == 0) return [];

        var currency = await _settings.GetCurrencyAsync(ct);
        var ids = vessels.Select(v => v.Id).ToList();
        var companyIds = vessels.Where(v => v.CompanyId != null).Select(v => v.CompanyId!.Value).Distinct().ToList();

        var companyNames = await _db.Companies.AsNoTracking().Where(c => companyIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, ct);
        var images = (await _db.VesselImages.AsNoTracking().Where(i => ids.Contains(i.VesselId))
                .OrderBy(i => i.SortOrder).Select(i => new { i.VesselId, i.Id }).ToListAsync(ct))
            .ToLookup(i => i.VesselId, i => $"/api/charter/vessels/{i.VesselId}/images/{i.Id}");

        var today = DateTime.UtcNow.Date;
        var bookedRows = await _db.CharterBookings.AsNoTracking()
            .Where(b => ids.Contains(b.VesselId) && CharterBookingStatus.Blocking.Contains(b.Status) && b.EndDate > today)
            .OrderBy(b => b.StartDate).Select(b => new { b.VesselId, b.StartDate, b.EndDate }).ToListAsync(ct);
        var booked = bookedRows.ToLookup(b => b.VesselId, b => new AvailabilityWindowDto { From = b.StartDate, To = b.EndDate });
        var docs = (await _db.VesselDocuments.AsNoTracking().Where(d => ids.Contains(d.VesselId)).OrderBy(d => d.ExpiresOn).ToListAsync(ct))
            .ToLookup(d => d.VesselId);
        var companyStates = await _db.Companies.AsNoTracking().Where(c => companyIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.ApprovalStatus, ct);

        Dictionary<Guid, string?>? reasons = null;
        if (start is not null && end is not null)
        {
            reasons = await UnavailableReasonsAsync(vessels, start.Value, end.Value, ct);
        }

        return vessels.Select(v =>
        {
            var label = VesselStatusLabels.ToLabel(v.Status);
            return new CharterVesselDto
            {
                Id = v.Id,
                Name = v.Name,
                ImoNumber = v.ImoNumber,
                Mmsi = v.Mmsi,
                Position = ToPosition(v),
                VesselType = v.VesselType,
                Capacity = v.Dwt,
                OperatingArea = v.OperatingArea,
                DailyRate = v.DailyRate,
                MobilizationCost = v.MobilizationCost,
                DemobilizationCost = v.DemobilizationCost,
                Currency = currency,
                Status = label,
                // Not-yet-approved vessels keep their own status; "Inactive" would wrongly suggest the owner switched them off.
                AvailabilityStatus = reasons is null || VesselAvailabilityRules.IsApprovalReason(reasons.GetValueOrDefault(v.Id))
                    // No date range given: a vessel booked today is Busy, not "Available".
                    ? (label == VesselStatusLabels.Available && booked[v.Id].Any(b => b.From <= today && b.To > today) ? VesselStatusLabels.Busy : label)
                    : VesselAvailabilityRules.DisplayStatus(reasons.GetValueOrDefault(v.Id)),
                BookedPeriods = booked[v.Id].ToList(),
                CompanyApprovalStatus = v.CompanyId is { } co ? companyStates.GetValueOrDefault(co) : null,
                CurrentPort = v.CurrentPort,
                YearBuilt = v.YearBuilt,
                ClassSociety = v.ClassSociety,
                CrewCount = v.CrewCount,
                Specs = CharterSpecs.ForVessel(v.VesselType, v.SpecsJson),
                Documents = docs[v.Id].Select(d => new VesselDocumentDto
                {
                    Id = d.Id,
                    DocType = d.DocType,
                    FileName = d.FileName,
                    ExpiresOn = d.ExpiresOn,
                    Expired = d.ExpiresOn < today,
                    ExpiringSoon = d.ExpiresOn >= today && d.ExpiresOn <= today.AddMonths(1),
                }).ToList(),
                ApprovalStatus = v.ApprovalStatus,
                CompanyId = v.CompanyId,
                CompanyName = v.CompanyId is { } cid ? companyNames.GetValueOrDefault(cid) : null,
                FlagCountry = v.FlagCountry,
                Notes = v.Notes,
                ImageUrls = images[v.Id].ToList(),
                Created = v.Created,
            };
        }).ToList();
    }

    // ---- helpers ----------------------------------------------------------------------------------

    private async Task<Vessel> GetOwnedAsync(Company company, Guid id, CancellationToken ct) =>
        // 404 (not 403) for other companies' vessels so ids can't be probed.
        await _db.Vessels.FirstOrDefaultAsync(v => v.Id == id && v.CompanyId == company.Id, ct)
        ?? throw CharterException.NotFound("The vessel");

    private async Task EnsureImoUniqueAsync(string? imo, Guid? excludeId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(imo)) return;
        var trimmed = imo.Trim();
        if (await _db.Vessels.AnyAsync(v => v.ImoNumber == trimmed && v.Id != excludeId, ct))
            throw CharterException.Conflict("A vessel with this IMO number already exists.");
    }

    private async Task EnsureMmsiUniqueAsync(string? mmsi, Guid? excludeId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(mmsi)) return;
        var trimmed = mmsi.Trim();
        if (await _db.Vessels.AnyAsync(v => v.Mmsi == trimmed && v.Id != excludeId, ct))
            throw CharterException.Conflict("A vessel with this MMSI number already exists.");
    }

    private static VesselPositionDto? ToPosition(Vessel v)
    {
        if (v.Mmsi is null || v.Latitude is not { } lat || v.Longitude is not { } lon || v.PositionAt is not { } at) return null;
        var port = Ais.PortLocator.Nearest(lat, lon);
        return new VesselPositionDto
        {
            Latitude = lat,
            Longitude = lon,
            SpeedKnots = v.SpeedKnots,
            CourseDegrees = v.CourseDegrees,
            At = DateTime.SpecifyKind(at, DateTimeKind.Utc),
            NearestPort = port?.Name,
            NearestPortCountry = port?.Country,
            NearestPortKm = port?.DistanceKm,
        };
    }

    private async Task ValidateAsync(SaveVesselRequest r, bool isCreate, string? existingType, CancellationToken ct)
    {
        var errors = new List<string>();

        if (isCreate && string.IsNullOrWhiteSpace(r.Name)) errors.Add("Name is required.");
        if (r.Name is { Length: > 200 }) errors.Add("Name is too long.");
        // Partial updates may leave MMSI out, but it can't be blanked once a vessel has to have one.
        if (string.IsNullOrWhiteSpace(r.Mmsi)) { if (isCreate || r.Mmsi is not null) errors.Add("MMSI is required."); }
        else if (!System.Text.RegularExpressions.Regex.IsMatch(r.Mmsi.Trim(), "^[0-9]{9}$"))
            errors.Add("MMSI must be exactly 9 digits.");

        if (isCreate && string.IsNullOrWhiteSpace(r.VesselType)) errors.Add("Vessel type is required.");
        if (r.VesselType is not null && !CharterVesselTypes.Concrete.Contains(r.VesselType))
            errors.Add($"Vessel type must be one of: {string.Join(", ", CharterVesselTypes.Concrete)}.");
        if (r.YearBuilt is { } yb && (yb < 1900 || yb > DateTime.UtcNow.Year + 1)) errors.Add("Year built is not valid.");
        if (r.CrewCount is < 0) errors.Add("Number of crew cannot be negative.");
        if (r.ClassSociety is { Length: > 100 }) errors.Add("Classification society is too long.");

        // Optional: 0 means not specified (a tug is chosen by bollard pull, not tonnage).
        if (r.Capacity is < 0) errors.Add("Capacity cannot be negative.");
        if (!string.IsNullOrWhiteSpace(r.ImoNumber) && !System.Text.RegularExpressions.Regex.IsMatch(r.ImoNumber.Trim(), "^[0-9]{7}$"))
            errors.Add("IMO number must be exactly 7 digits.");

        if (isCreate && string.IsNullOrWhiteSpace(r.OperatingArea)) errors.Add("Operating area is required.");
        if (!string.IsNullOrWhiteSpace(r.OperatingArea))
        {
            var areas = await _settings.GetAreasAsync(ct);
            if (!areas.Any(a => string.Equals(a.Name, r.OperatingArea.Trim(), StringComparison.OrdinalIgnoreCase)))
                errors.Add("Operating area must be one of the configured areas.");
        }

        if (isCreate && r.DailyRate is null) errors.Add("Daily rental rate is required.");
        if (r.DailyRate is <= 0) errors.Add("Daily rental rate must be greater than zero.");
        if (r.MobilizationCost is < 0) errors.Add("Mobilization cost cannot be negative.");
        if (r.DemobilizationCost is < 0) errors.Add("Demobilization cost cannot be negative.");

        if (r.Status is not null && VesselStatusLabels.ToStored(r.Status) is null)
            errors.Add($"Status must be one of: {string.Join(", ", VesselStatusLabels.All)}.");

        // Specs are checked against the type being saved (the existing one on a partial update).
        if (r.Specs is not null)
        {
            var type = r.VesselType ?? existingType;
            if (type is null || !CharterVesselTypes.Concrete.Contains(type)) errors.Add("Pick a vessel type before adding specifications.");
            else CharterSpecs.Normalize(type, r.Specs, errors);
        }

        if (errors.Count > 0) throw new CharterException(string.Join(" ", errors));
    }

    private static void Apply(Vessel v, SaveVesselRequest r)
    {
        if (r.Name is not null) v.Name = r.Name.Trim();
        if (r.ImoNumber is not null) v.ImoNumber = string.IsNullOrWhiteSpace(r.ImoNumber) ? null : r.ImoNumber.Trim();
        if (r.Mmsi is not null)
        {
            var mmsi = string.IsNullOrWhiteSpace(r.Mmsi) ? null : r.Mmsi.Trim();
            if (mmsi != v.Mmsi)
            {
                // A different ship: the old position no longer belongs to this vessel.
                v.Mmsi = mmsi;
                v.Latitude = v.Longitude = v.SpeedKnots = v.CourseDegrees = null;
                v.PositionAt = null;
            }
        }
        if (r.VesselType is not null) v.VesselType = r.VesselType;
        if (r.Capacity is not null) v.Dwt = r.Capacity.Value;
        if (r.OperatingArea is not null) v.OperatingArea = r.OperatingArea.Trim();
        if (r.DailyRate is not null) v.DailyRate = r.DailyRate;
        if (r.MobilizationCost is not null) v.MobilizationCost = r.MobilizationCost;
        if (r.DemobilizationCost is not null) v.DemobilizationCost = r.DemobilizationCost;
        if (r.Status is not null) v.Status = VesselStatusLabels.ToStored(r.Status)!;
        if (r.FlagCountry is not null) v.FlagCountry = r.FlagCountry.Trim();
        if (r.Notes is not null) v.Notes = r.Notes.Trim();
        if (r.YearBuilt is not null) v.YearBuilt = r.YearBuilt;
        if (r.ClassSociety is not null) v.ClassSociety = string.IsNullOrWhiteSpace(r.ClassSociety) ? null : r.ClassSociety.Trim();
        if (r.CrewCount is not null) v.CrewCount = r.CrewCount;
        if (r.Specs is not null) v.SpecsJson = CharterSpecs.Normalize(v.VesselType, r.Specs, []);
        v.MobilizationCost ??= 0;
        v.DemobilizationCost ??= 0;
    }
}
