using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Seasbroker.Infrastructure.Persistence;
using Seasbroker.Infrastructure.Persistence.Entities;

namespace Seasbroker.Modules.Charter.Application;

public static class CharterConstants
{
    public const string SuperuserPolicy = "Superuser";
    public const string ClientPolicy = "Client";
    public const string CompanyPolicy = "Company";

    public const int MaxPerPage = 100;
    public const int MaxVesselImages = 8;
    public const long MaxImageBytes = 5 * 1024 * 1024;
    public const long MaxDocumentBytes = 10 * 1024 * 1024;
    public static readonly string[] AllowedImageTypes = ["image/jpeg", "image/png", "image/webp"];
}

public static class SettingKeys
{
    public const string Currency = "charter.currency";
    public const string Areas = "charter.areas";
    public const string FreeCancellationDays = "charter.cancellation.freeDaysBeforeStart";
    public const string LateCancellationFeePercent = "charter.cancellation.lateFeePercent";
    public const string DefaultQuotationValidityDays = "charter.quotation.defaultValidityDays";
    public const string MinScore = "charter.matching.minScore";
    public const string MaxResults = "charter.matching.maxResults";
}

public class CharterException : Exception
{
    public CharterException(string message, int statusCode = StatusCodes.Status400BadRequest, string? details = null)
        : base(message)
    {
        StatusCode = statusCode;
        Details = details;
    }

    public int StatusCode { get; }

    public string? Details { get; }

    public static CharterException NotFound(string what = "The requested resource") =>
        new($"{what} wasn't found.", StatusCodes.Status404NotFound);

    public static CharterException Conflict(string message) => new(message, StatusCodes.Status409Conflict);

    public static CharterException Forbidden(string message = "Access denied.") => new(message, StatusCodes.Status403Forbidden);
}

public class ErrorResponse
{
    [JsonPropertyName("message")] public string Message { get; set; } = string.Empty;
    [JsonPropertyName("status")] public int Status { get; set; }
    [JsonPropertyName("data")] public object Data { get; set; } = new { };
}

/// <summary>Same envelope the other modules use for lists.</summary>
public class PagedResult<T>
{
    [JsonPropertyName("page")] public int Page { get; set; }
    [JsonPropertyName("perPage")] public int PerPage { get; set; }
    [JsonPropertyName("totalItems")] public int TotalItems { get; set; }
    [JsonPropertyName("totalPages")] public int TotalPages { get; set; }
    [JsonPropertyName("items")] public IReadOnlyList<T> Items { get; set; } = Array.Empty<T>();

    public static async Task<PagedResult<T>> FromQueryAsync(IQueryable<T> query, int page, int perPage, CancellationToken ct)
    {
        page = Math.Max(1, page);
        perPage = Math.Clamp(perPage, 1, CharterConstants.MaxPerPage);
        var total = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * perPage).Take(perPage).ToListAsync(ct);
        return new PagedResult<T>
        {
            Page = page,
            PerPage = perPage,
            TotalItems = total,
            TotalPages = total == 0 ? 0 : (int)Math.Ceiling(total / (double)perPage),
            Items = items,
        };
    }

    public PagedResult<TOut> Map<TOut>(Func<T, TOut> map) => new()
    {
        Page = Page, PerPage = PerPage, TotalItems = TotalItems, TotalPages = TotalPages,
        Items = Items.Select(map).ToList(),
    };
}

/// <summary>Pure business rules - no I/O, so they're unit-tested directly.</summary>
public static class CharterRules
{
    public static decimal Round(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    /// <summary>Total Rental = Daily Rate x Days; Estimated Total = Rental + Mobilization + Demobilization.</summary>
    public static (decimal TotalRental, decimal EstimatedTotal) ComputeCosts(
        decimal dailyRate, int days, decimal mobilization, decimal demobilization)
    {
        var rental = Round(dailyRate * days);
        return (rental, Round(rental + mobilization + demobilization));
    }

    /// <summary>Charter dates are whole UTC days.</summary>
    public static DateTime NormalizeDate(DateTime d) =>
        DateTime.SpecifyKind(d.Kind == DateTimeKind.Local ? d.ToUniversalTime().Date : d.Date, DateTimeKind.Utc);

    /// <summary>Half-open range overlap: [aStart, aEnd) vs [bStart, bEnd).</summary>
    public static bool Overlaps(DateTime aStart, DateTime aEnd, DateTime bStart, DateTime bEnd) =>
        aStart < bEnd && aEnd > bStart;

    private static readonly Dictionary<string, string[]> RequestTransitions = new()
    {
        [CharterRequestStatus.Draft] = [CharterRequestStatus.Submitted, CharterRequestStatus.Cancelled],
        [CharterRequestStatus.Submitted] = [CharterRequestStatus.UnderReview, CharterRequestStatus.Matched, CharterRequestStatus.Cancelled],
        [CharterRequestStatus.UnderReview] = [CharterRequestStatus.Matched, CharterRequestStatus.Rejected, CharterRequestStatus.Cancelled],
        [CharterRequestStatus.Matched] = [CharterRequestStatus.QuotationRequested, CharterRequestStatus.UnderReview, CharterRequestStatus.Rejected, CharterRequestStatus.Cancelled],
        [CharterRequestStatus.QuotationRequested] = [CharterRequestStatus.QuotationSent, CharterRequestStatus.Matched, CharterRequestStatus.Accepted, CharterRequestStatus.Cancelled],
        [CharterRequestStatus.QuotationSent] = [CharterRequestStatus.QuotationRequested, CharterRequestStatus.Matched, CharterRequestStatus.Accepted, CharterRequestStatus.Cancelled],
        [CharterRequestStatus.Accepted] = [CharterRequestStatus.Completed, CharterRequestStatus.Cancelled],
    };

    public static bool CanTransition(string from, string to) =>
        RequestTransitions.TryGetValue(from, out var next) && next.Contains(to);

    private static readonly Dictionary<string, string[]> BookingTransitions = new()
    {
        [CharterBookingStatus.PendingConfirmation] = [CharterBookingStatus.Confirmed, CharterBookingStatus.Cancelled],
        [CharterBookingStatus.Confirmed] = [CharterBookingStatus.InProgress, CharterBookingStatus.Cancelled],
        [CharterBookingStatus.InProgress] = [CharterBookingStatus.Completed],
    };

    public static bool CanTransitionBooking(string from, string to) =>
        BookingTransitions.TryGetValue(from, out var next) && next.Contains(to);

    /// <summary>
    /// Free cancellation up to <paramref name="freeDaysBeforeStart"/> days before the start; after that
    /// <paramref name="lateFeePercent"/> of the estimated total is charged. Starting charters are not cancellable.
    /// </summary>
    public static decimal CancellationFee(
        DateTime startDate, DateTime nowUtc, decimal estimatedTotal, int freeDaysBeforeStart, decimal lateFeePercent)
    {
        var daysLeft = (startDate.Date - nowUtc.Date).TotalDays;
        return daysLeft >= freeDaysBeforeStart ? 0m : Round(estimatedTotal * lateFeePercent / 100m);
    }

    public static string NewReference(string prefix, DateTime nowUtc) =>
        $"{prefix}-{nowUtc:yyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
}

/// <summary>Reads charter configuration from system_settings, falling back to documented defaults.</summary>
public interface ICharterSettings
{
    Task<string> GetCurrencyAsync(CancellationToken ct = default);
    Task<IReadOnlyList<AreaDefinition>> GetAreasAsync(CancellationToken ct = default);
    Task<CancellationRules> GetCancellationRulesAsync(CancellationToken ct = default);
    Task<int> GetQuotationValidityDaysAsync(CancellationToken ct = default);
    Task<decimal> GetMinScoreAsync(CancellationToken ct = default);
    Task<int> GetMaxResultsAsync(CancellationToken ct = default);
}

public sealed record AreaDefinition(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("group")] string? Group);

public sealed record CancellationRules(int FreeDaysBeforeStart, decimal LateFeePercent);

public class CharterSettings : ICharterSettings
{
    public const string DefaultCurrency = "USD";

    public static readonly IReadOnlyList<AreaDefinition> DefaultAreas =
    [
        new("Red Sea", "Middle East"),
        new("Gulf of Suez", "Middle East"),
        new("Arabian Gulf", "Middle East"),
        new("Gulf of Aden", "Middle East"),
        new("Mediterranean", "Mediterranean"),
        new("North Sea", "Europe"),
        new("West Africa", "Africa"),
        new("Gulf of Guinea", "Africa"),
    ];

    private readonly SeasbrokerDbContext _db;

    public CharterSettings(SeasbrokerDbContext db) => _db = db;

    private async Task<string?> GetAsync(string key, CancellationToken ct) =>
        await _db.SystemSettings.AsNoTracking().Where(s => s.Key == key).Select(s => s.Value).FirstOrDefaultAsync(ct);

    private async Task<int> GetIntAsync(string key, int fallback, CancellationToken ct) =>
        int.TryParse(await GetAsync(key, ct), out var v) && v >= 0 ? v : fallback;

    private async Task<decimal> GetDecimalAsync(string key, decimal fallback, CancellationToken ct) =>
        decimal.TryParse(await GetAsync(key, ct), System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var v) && v >= 0 ? v : fallback;

    public async Task<string> GetCurrencyAsync(CancellationToken ct = default)
    {
        var v = (await GetAsync(SettingKeys.Currency, ct))?.Trim().ToUpperInvariant();
        return string.IsNullOrEmpty(v) ? DefaultCurrency : v;
    }

    public async Task<IReadOnlyList<AreaDefinition>> GetAreasAsync(CancellationToken ct = default)
    {
        var raw = await GetAsync(SettingKeys.Areas, ct);
        if (!string.IsNullOrWhiteSpace(raw))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<List<AreaDefinition>>(raw);
                if (parsed is { Count: > 0 })
                {
                    return parsed.Where(a => !string.IsNullOrWhiteSpace(a.Name)).ToList();
                }
            }
            catch (JsonException)
            {
                // Malformed admin input: fall back rather than break every form.
            }
        }

        return DefaultAreas;
    }

    public async Task<CancellationRules> GetCancellationRulesAsync(CancellationToken ct = default) =>
        new(await GetIntAsync(SettingKeys.FreeCancellationDays, 7, ct),
            Math.Min(100m, await GetDecimalAsync(SettingKeys.LateCancellationFeePercent, 25m, ct)));

    public Task<int> GetQuotationValidityDaysAsync(CancellationToken ct = default) =>
        GetIntAsync(SettingKeys.DefaultQuotationValidityDays, 7, ct);

    public Task<decimal> GetMinScoreAsync(CancellationToken ct = default) =>
        GetDecimalAsync(SettingKeys.MinScore, 0m, ct);

    public async Task<int> GetMaxResultsAsync(CancellationToken ct = default) =>
        Math.Clamp(await GetIntAsync(SettingKeys.MaxResults, 3, ct), 1, 10);
}

/// <summary>The authenticated caller and, for company users, their company.</summary>
public interface ICharterUser
{
    /// <summary>The signed-in user, or null for a visitor.</summary>
    Guid? UserId { get; }

    Guid RequireUserId();

    Task<Company> RequireCompanyAsync(CancellationToken ct = default);

    bool IsSuperuser { get; }
}

public class CharterUser : ICharterUser
{
    private readonly IHttpContextAccessor _http;
    private readonly SeasbrokerDbContext _db;

    public CharterUser(IHttpContextAccessor http, SeasbrokerDbContext db)
    {
        _http = http;
        _db = db;
    }

    public bool IsSuperuser => _http.HttpContext?.User.IsInRole("Superuser") == true;

    public Guid? UserId
    {
        get
        {
            var user = _http.HttpContext?.User;
            var claim = user?.FindFirstValue(ClaimTypes.NameIdentifier) ?? user?.FindFirstValue("sub");
            return Guid.TryParse(claim, out var id) ? id : null;
        }
    }

    public Guid RequireUserId() =>
        UserId ?? throw new CharterException("Authentication is required.", StatusCodes.Status401Unauthorized);

    public async Task<Company> RequireCompanyAsync(CancellationToken ct = default)
    {
        var userId = RequireUserId();
        return await _db.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.OwnerUserId == userId, ct)
               ?? throw CharterException.Forbidden("No company is linked to this account.");
    }
}

/// <summary>Availability of a vessel for a date range. Single source of truth for matching, quotations and bookings.</summary>
public static class VesselAvailabilityRules
{
    /// <summary>Why a vessel can't be chartered for the range, or null if it can.</summary>
    public static string? Unavailable(
        Vessel vessel,
        Company? company,
        DateTime start,
        DateTime end,
        IEnumerable<(DateTime Start, DateTime End)> blockingBookings,
        IReadOnlyCollection<(DateTime From, DateTime To)> declaredWindows)
    {
        if (vessel.Status == VesselStatus.Maintenance) return "UnderMaintenance";
        if (vessel.Status == VesselStatus.Inactive) return "Inactive";
        if (vessel.Status == VesselStatus.Busy) return "Busy";
        if (vessel.ApprovalStatus != ApprovalState.Approved) return "NotApproved";
        if (company is null || company.ApprovalStatus != ApprovalState.Approved) return "CompanyNotApproved";
        if (blockingBookings.Any(b => CharterRules.Overlaps(b.Start, b.End, start, end))) return "Busy";

        // Declared windows are optional; when present the whole charter must fit inside one.
        if (declaredWindows.Count > 0 && !declaredWindows.Any(w => w.From <= start && w.To >= end)) return "OutsideAvailability";
        return null;
    }

    /// <summary>Display status: stored status, or Busy when booked in the range.</summary>
    public static bool IsApprovalReason(string? reason) => reason is "NotApproved" or "CompanyNotApproved";

    public static string DisplayStatus(string? unavailableReason) => unavailableReason switch
    {
        null => "Available",
        "Busy" or "OutsideAvailability" => "Busy",
        "UnderMaintenance" => "UnderMaintenance",
        _ => "Inactive",
    };
}
