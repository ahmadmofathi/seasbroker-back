using Microsoft.EntityFrameworkCore;
using Seasbroker.Infrastructure.Persistence;
using Seasbroker.Infrastructure.Persistence.Entities;

namespace Seasbroker.Modules.Charter.Application;

/// <summary>Who is acting on a booking. Exactly one of the three applies.</summary>
public readonly record struct BookingActor(Guid UserId, Guid? ClientId, Guid? CompanyId, bool IsAdmin)
{
    public static BookingActor Client(Guid userId) => new(userId, userId, null, false);
    public static BookingActor ForCompany(Guid userId, Guid companyId) => new(userId, null, companyId, false);
    public static BookingActor Admin(Guid userId) => new(userId, null, null, true);
}

public interface ICharterBookingService
{
    Task<PagedResult<CharterBookingDto>> ListAsync(BookingActor actor, string? status, int page, int perPage, CancellationToken ct);
    Task<CharterBookingDto> GetAsync(BookingActor actor, Guid id, CancellationToken ct);
    Task<CharterBookingDto> ConfirmAsync(BookingActor actor, Guid id, CancellationToken ct);
    Task<CharterBookingDto> StartAsync(BookingActor actor, Guid id, CancellationToken ct);
    Task<CharterBookingDto> CompleteAsync(BookingActor actor, Guid id, CancellationToken ct);
    Task<CharterBookingDto> CancelAsync(BookingActor actor, Guid id, string? reason, CancellationToken ct);
}

public class CharterBookingService : ICharterBookingService
{
    private readonly SeasbrokerDbContext _db;
    private readonly ICharterSettings _settings;
    private readonly CharterMapper _mapper;
    private readonly ICharterNotifier _notifier;

    public CharterBookingService(SeasbrokerDbContext db, ICharterSettings settings, CharterMapper mapper, ICharterNotifier notifier)
    {
        _db = db;
        _settings = settings;
        _mapper = mapper;
        _notifier = notifier;
    }

    public async Task<PagedResult<CharterBookingDto>> ListAsync(BookingActor actor, string? status, int page, int perPage, CancellationToken ct)
    {
        var query = Visible(actor).AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(b => b.Status == status);

        var paged = await PagedResult<CharterBooking>.FromQueryAsync(query.OrderByDescending(b => b.Created), page, perPage, ct);
        return new PagedResult<CharterBookingDto>
        {
            Page = paged.Page, PerPage = paged.PerPage, TotalItems = paged.TotalItems, TotalPages = paged.TotalPages,
            Items = await _mapper.MapBookingsAsync(paged.Items.ToList(), ct),
        };
    }

    public async Task<CharterBookingDto> GetAsync(BookingActor actor, Guid id, CancellationToken ct)
    {
        var booking = await Visible(actor).AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, ct)
                      ?? throw CharterException.NotFound("The booking");
        return (await _mapper.MapBookingsAsync([booking], ct))[0];
    }

    public async Task<CharterBookingDto> ConfirmAsync(BookingActor actor, Guid id, CancellationToken ct)
    {
        EnsureOperator(actor);
        var booking = await LoadAsync(actor, id, ct);
        Transition(booking, CharterBookingStatus.Confirmed);
        await _db.SaveChangesAsync(ct);

        await _notifier.BookingConfirmedAsync(booking, ct);
        return (await _mapper.MapBookingsAsync([booking], ct))[0];
    }

    public async Task<CharterBookingDto> StartAsync(BookingActor actor, Guid id, CancellationToken ct)
    {
        EnsureOperator(actor);
        var booking = await LoadAsync(actor, id, ct);
        if (booking.StartDate.Date > DateTime.UtcNow.Date)
            throw CharterException.Conflict("The charter can't start before its start date.");

        Transition(booking, CharterBookingStatus.InProgress);
        await _db.SaveChangesAsync(ct);

        await _notifier.BookingProgressAsync(booking, completed: false, actor.UserId, ct);
        return (await _mapper.MapBookingsAsync([booking], ct))[0];
    }

    public async Task<CharterBookingDto> CompleteAsync(BookingActor actor, Guid id, CancellationToken ct)
    {
        EnsureOperator(actor);
        var booking = await LoadAsync(actor, id, ct);
        Transition(booking, CharterBookingStatus.Completed);

        var request = await _db.CharterRequests.FirstAsync(r => r.Id == booking.CharterRequestId, ct);
        request.Status = CharterRequestStatus.Completed;
        await _db.SaveChangesAsync(ct);

        await _notifier.BookingProgressAsync(booking, completed: true, actor.UserId, ct);
        return (await _mapper.MapBookingsAsync([booking], ct))[0];
    }

    public async Task<CharterBookingDto> CancelAsync(BookingActor actor, Guid id, string? reason, CancellationToken ct)
    {
        var booking = await LoadAsync(actor, id, ct);
        Transition(booking, CharterBookingStatus.Cancelled);

        var now = DateTime.UtcNow;
        booking.CancelledAt = now;
        booking.CancelledBy = actor.UserId;
        booking.CancellationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();

        // Only a client walking away late pays; a company or admin cancelling never charges the client.
        var rules = await _settings.GetCancellationRulesAsync(ct);
        booking.CancellationFee = actor.ClientId is not null
            ? CharterRules.CancellationFee(booking.StartDate, now, booking.EstimatedTotalCost, rules.FreeDaysBeforeStart, rules.LateFeePercent)
            : 0m;

        var request = await _db.CharterRequests.FirstAsync(r => r.Id == booking.CharterRequestId, ct);
        // Client cancelled: the whole request is over. Company/admin cancelled: client may choose another vessel.
        request.Status = actor.ClientId is not null ? CharterRequestStatus.Cancelled : CharterRequestStatus.Matched;
        await _db.SaveChangesAsync(ct);

        await _notifier.BookingCancelledAsync(booking, actor.UserId, ct);
        return (await _mapper.MapBookingsAsync([booking], ct))[0];
    }

    // ---- internals ---------------------------------------------------------------------------------------

    /// <summary>Bookings the actor may see: own as client, own company's, or all for admins.</summary>
    private IQueryable<CharterBooking> Visible(BookingActor actor)
    {
        if (actor.IsAdmin) return _db.CharterBookings;
        if (actor.CompanyId is { } companyId) return _db.CharterBookings.Where(b => b.CompanyId == companyId);
        return _db.CharterBookings.Where(b => b.ClientUserId == actor.UserId);
    }

    private async Task<CharterBooking> LoadAsync(BookingActor actor, Guid id, CancellationToken ct) =>
        await Visible(actor).FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw CharterException.NotFound("The booking");

    private static void EnsureOperator(BookingActor actor)
    {
        if (actor.ClientId is not null) throw CharterException.Forbidden("Only the vessel's company or an administrator can do this.");
    }

    private static void Transition(CharterBooking booking, string to)
    {
        if (!CharterRules.CanTransitionBooking(booking.Status, to))
            throw CharterException.Conflict($"A {booking.Status} booking can't move to {to}.");
        booking.Status = to;
    }
}
