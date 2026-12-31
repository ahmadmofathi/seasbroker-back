using Microsoft.EntityFrameworkCore;
using Seasbroker.Infrastructure.Persistence;
using Seasbroker.Infrastructure.Persistence.Entities;
using Seasbroker.Modules.Charter.Application;

namespace Seasbroker.Modules.Charter.Tests;

public sealed class RecordingNotifier : ICharterNotifier
{
    public List<string> Events { get; } = [];

    public Task RequestSubmittedAsync(CharterRequest request, CancellationToken ct) => Add("request-submitted");
    public Task MatchFoundAsync(CharterRequest request, IReadOnlyCollection<CharterMatchResult> matches, CancellationToken ct) =>
        matches.Count > 0 ? Add("match-found") : Task.CompletedTask;
    public Task QuotationRequestedAsync(CharterQuotation quotation, CharterRequest request, CancellationToken ct) => Add("quotation-requested");
    public Task QuotationSubmittedAsync(CharterQuotation quotation, CharterRequest request, CancellationToken ct) => Add("quotation-submitted");
    public Task QuotationDecisionAsync(CharterQuotation quotation, CharterRequest request, bool accepted, CancellationToken ct) =>
        Add(accepted ? "quotation-accepted" : "quotation-rejected");
    public Task BookingConfirmedAsync(CharterBooking booking, CancellationToken ct) => Add("booking-confirmed");
    public Task BookingCancelledAsync(CharterBooking booking, Guid cancelledBy, CancellationToken ct) => Add("booking-cancelled");

    public Task QuotationDeclinedAsync(CharterQuotation quotation, CharterRequest request, CancellationToken ct) => Add("quotation-declined");
    public Task BookingProgressAsync(CharterBooking booking, bool completed, Guid actorId, CancellationToken ct) =>
        Add(completed ? "booking-completed" : "booking-started");
    public Task RequestStatusChangedAsync(CharterRequest request, CancellationToken ct) => Add("request-status");
    public Task CompanyReviewedAsync(Company company, CancellationToken ct) => Add("company-reviewed");
    public Task VesselReviewedAsync(Vessel vessel, CancellationToken ct) => Add("vessel-reviewed");
    public Task CounterOfferAsync(CharterQuotation quotation, CharterRequest request, CancellationToken ct) => Add("counter-offer");
    public Task VesselEditedAsync(Vessel vessel, CancellationToken ct) => Add("vessel-edited");
    public Task ChatMessageAsync(CharterMessage message, CharterRequest request, Guid recipient, CancellationToken ct) => Add("chat");
    public Task DocumentExpiringAsync(VesselDocument document, Vessel vessel, Guid ownerUserId, CancellationToken ct) => Add("document-expiring");

    private Task Add(string e)
    {
        Events.Add(e);
        return Task.CompletedTask;
    }
}

/// <summary>An in-memory database plus the real services wired the way the DI container does.</summary>
public sealed class TestWorld : IDisposable
{
    public static readonly DateTime Start = DateTime.UtcNow.Date.AddDays(30);

    public SeasbrokerDbContext Db { get; }
    public RecordingNotifier Notifier { get; } = new();
    public CharterSettings Settings { get; }
    public CharterVesselService Vessels { get; }
    public CharterMatchingService Matching { get; }
    public CharterMapper Mapper { get; }
    public CharterRequestService Requests { get; }
    public CharterQuotationService Quotations { get; }
    public CharterBookingService Bookings { get; }

    public TestWorld()
    {
        var options = new DbContextOptionsBuilder<SeasbrokerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        Db = new SeasbrokerDbContext(options);
        Settings = new CharterSettings(Db);
        Vessels = new CharterVesselService(Db, Settings, null!, Notifier);
        Matching = new CharterMatchingService(Db, Settings, Vessels);
        Mapper = new CharterMapper(Db, Vessels);
        Requests = new CharterRequestService(Db, Settings, Matching, Vessels, Notifier);
        Quotations = new CharterQuotationService(Db, Settings, Vessels, Mapper, Notifier);
        Bookings = new CharterBookingService(Db, Settings, Mapper, Notifier);
    }

    public Company AddCompany(string name = "Acme Marine", string approval = ApprovalState.Approved)
    {
        var company = new Company
        {
            Name = name,
            OwnerUserId = Guid.NewGuid(),
            ContactEmail = $"{name.Replace(' ', '.').ToLowerInvariant()}@example.com",
            ApprovalStatus = approval,
        };
        Db.Companies.Add(company);
        Db.SaveChanges();
        return company;
    }

    public Vessel AddVessel(
        Company company,
        string name = "MV Test",
        string type = CharterVesselTypes.SupplyBoat,
        double capacity = 1000,
        string area = "Red Sea",
        decimal daily = 1000,
        decimal mob = 500,
        decimal demob = 250,
        string status = VesselStatus.Active,
        string approval = ApprovalState.Approved)
    {
        var vessel = new Vessel
        {
            Name = name,
            VesselType = type,
            Dwt = capacity,
            CurrentPort = area,
            OperatingArea = area,
            DailyRate = daily,
            MobilizationCost = mob,
            DemobilizationCost = demob,
            Status = status,
            ApprovalStatus = approval,
            CompanyId = company.Id,
        };
        Db.Vessels.Add(vessel);
        Db.SaveChanges();
        return vessel;
    }

    public CreateCharterRequestRequest NewRequest(
        string area = "Red Sea", string type = "Supply Boat", int days = 10, double capacity = 500, DateTime? start = null, bool submit = true) =>
        new()
        {
            Area = area,
            VesselType = type,
            DurationDays = days,
            RequiredCapacity = capacity,
            StartDate = start ?? Start,
            Submit = submit,
        };

    public void Dispose() => Db.Dispose();
}
