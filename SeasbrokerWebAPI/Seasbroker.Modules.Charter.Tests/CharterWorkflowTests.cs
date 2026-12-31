using Microsoft.EntityFrameworkCore;
using Seasbroker.Infrastructure.Persistence.Entities;
using Seasbroker.Modules.Charter.Application;

namespace Seasbroker.Modules.Charter.Tests;

public class CharterRequestTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    [Fact]
    public async Task ValidRequest_IsSavedAsDraft_WithReference()
    {
        using var w = new TestWorld();
        var client = Guid.NewGuid();

        var dto = await w.Requests.CreateAsync(client, w.NewRequest(submit: false), Ct);

        Assert.Equal(CharterRequestStatus.Draft, dto.Status);
        Assert.StartsWith("CH-", dto.ReferenceNumber);
        Assert.Equal(TestWorld.Start.AddDays(10), dto.EndDate);
    }

    [Theory]
    [InlineData("", "Supply Boat", 10, 500)]            // area missing
    [InlineData("Narnia", "Supply Boat", 10, 500)]      // unknown area
    [InlineData("Red Sea", "Submarine", 10, 500)]       // unknown type
    [InlineData("Red Sea", "Supply Boat", 0, 500)]      // duration
    [InlineData("Red Sea", "Supply Boat", 366, 500)]
    [InlineData("Red Sea", "Supply Boat", 10, -5)]      // capacity (0 is fine: not specified)
    public async Task InvalidRequests_AreRejected(string area, string type, int days, double capacity)
    {
        using var w = new TestWorld();

        await Assert.ThrowsAsync<CharterException>(() =>
            w.Requests.CreateAsync(Guid.NewGuid(), w.NewRequest(area, type, days, capacity), Ct));
        Assert.Empty(w.Db.CharterRequests);
    }

    [Fact]
    public async Task StartDateInThePast_IsRejected()
    {
        using var w = new TestWorld();

        await Assert.ThrowsAsync<CharterException>(() =>
            w.Requests.CreateAsync(Guid.NewGuid(), w.NewRequest(start: DateTime.UtcNow.Date.AddDays(-1)), Ct));
    }

    [Fact]
    public async Task Submit_WithMatchingVessels_MovesToMatched_AndNotifiesOnce()
    {
        using var w = new TestWorld();
        w.AddVessel(w.AddCompany());

        var dto = await w.Requests.CreateAsync(Guid.NewGuid(), w.NewRequest(), Ct);

        Assert.Equal(CharterRequestStatus.Matched, dto.Status);
        Assert.Single(dto.Matches!);
        Assert.Equal("Best Match", dto.Matches![0].Label);
        Assert.Contains("request-submitted", w.Notifier.Events);
        Assert.Contains("match-found", w.Notifier.Events);
    }

    [Fact]
    public async Task Submit_WithoutMatches_GoesToUnderReview_ForAdminAttention()
    {
        using var w = new TestWorld();

        var dto = await w.Requests.CreateAsync(Guid.NewGuid(), w.NewRequest(), Ct);

        Assert.Equal(CharterRequestStatus.UnderReview, dto.Status);
        Assert.Empty(dto.Matches!);
        Assert.DoesNotContain("match-found", w.Notifier.Events);
    }

    [Fact]
    public async Task SubmittingTwice_IsRejected()
    {
        using var w = new TestWorld();
        var client = Guid.NewGuid();
        var dto = await w.Requests.CreateAsync(client, w.NewRequest(), Ct);

        await Assert.ThrowsAsync<CharterException>(() => w.Requests.SubmitAsync(client, dto.Id, Ct));
    }

    [Fact]
    public async Task Preview_RanksWithoutStoringAnything()
    {
        using var w = new TestWorld();
        w.AddVessel(w.AddCompany());

        var result = await w.Requests.PreviewAsync(
            new FindMatchesRequest { Area = "Red Sea", VesselType = "Any", DurationDays = 5, RequiredCapacity = 100, StartDate = TestWorld.Start }, Ct);

        Assert.Single(result);
        Assert.Empty(w.Db.CharterRequests);
        Assert.Empty(w.Db.CharterMatchResults);
    }

    [Fact]
    public async Task ClientsOnlySeeTheirOwnRequests()
    {
        using var w = new TestWorld();
        var alice = Guid.NewGuid();
        var bob = Guid.NewGuid();
        var aliceRequest = await w.Requests.CreateAsync(alice, w.NewRequest(), Ct);
        await w.Requests.CreateAsync(bob, w.NewRequest(), Ct);

        var bobList = await w.Requests.ListForClientAsync(bob, null, 1, 50, Ct);

        Assert.Single(bobList.Items);
        Assert.DoesNotContain(bobList.Items, r => r.Id == aliceRequest.Id);
        var ex = await Assert.ThrowsAsync<CharterException>(() => w.Requests.GetForClientAsync(bob, aliceRequest.Id, Ct));
        Assert.Equal(404, ex.StatusCode);
        await Assert.ThrowsAsync<CharterException>(() => w.Requests.CancelAsync(bob, aliceRequest.Id, Ct));
    }

    [Fact]
    public async Task CompaniesOnlySeeRequestsTouchingTheirOwnVessels_AndOnlyTheirOwnMatch()
    {
        using var w = new TestWorld();
        var mine = w.AddCompany("Mine");
        var rival = w.AddCompany("Rival");
        w.AddVessel(mine, "Mine1");
        w.AddVessel(rival, "Rival1");
        var request = await w.Requests.CreateAsync(Guid.NewGuid(), w.NewRequest(), Ct);
        var unrelated = w.AddCompany("Unrelated");

        var detail = await w.Requests.GetForCompanyAsync(mine, request.Id, Ct);

        Assert.Equal("Mine1", detail.Matches!.Single().Vessel!.Name); // competitor's offer is not revealed
        await Assert.ThrowsAsync<CharterException>(() => w.Requests.GetForCompanyAsync(unrelated, request.Id, Ct));
        Assert.Empty((await w.Requests.ListForCompanyAsync(unrelated, 1, 50, Ct)).Items);
    }

    [Fact]
    public async Task Rematch_PicksUpNewlyAvailableVessels()
    {
        using var w = new TestWorld();
        var client = Guid.NewGuid();
        var request = await w.Requests.CreateAsync(client, w.NewRequest(), Ct);
        Assert.Equal(CharterRequestStatus.UnderReview, request.Status);

        w.AddVessel(w.AddCompany());
        var again = await w.Requests.RematchAsync(client, request.Id, Ct);

        Assert.Equal(CharterRequestStatus.Matched, again.Status);
        Assert.Single(again.Matches!);
    }
}

public class CharterQuotationAndBookingTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private sealed record Scenario(TestWorld World, Company Company, Vessel Vessel, Guid Client, CharterRequestDto Request);

    private static async Task<Scenario> Matched(TestWorld w, Guid? client = null, string name = "MV One")
    {
        var company = w.Db.Companies.FirstOrDefault() ?? w.AddCompany();
        var vessel = w.Db.Vessels.FirstOrDefault(v => v.Name == name) ?? w.AddVessel(company, name);
        var clientId = client ?? Guid.NewGuid();
        var request = await w.Requests.CreateAsync(clientId, w.NewRequest(), Ct);
        return new Scenario(w, company, vessel, clientId, request);
    }

    private static Task<CharterQuotationDto> Request(Scenario s) =>
        s.World.Quotations.RequestAsync(s.Client, s.Request.Id, s.Request.Matches![0].Id, Ct);

    private static Task<CharterQuotationDto> Submit(Scenario s, Guid quotationId, decimal rate = 900) =>
        s.World.Quotations.SubmitAsync(s.Company, quotationId,
            new SubmitQuotationRequest { DailyRate = rate, MobilizationCost = 100, DemobilizationCost = 50, ValidityDays = 5 }, Ct);

    [Fact]
    public async Task FullHappyPath_RequestQuoteAcceptConfirmStartComplete()
    {
        using var w = new TestWorld();
        var s = await Matched(w);

        var requested = await Request(s);
        Assert.Equal(CharterQuotationStatus.Requested, requested.Status);
        Assert.Equal(CharterRequestStatus.QuotationRequested, w.Db.CharterRequests.Single().Status);

        var submitted = await Submit(s, requested.Id, rate: 900);
        Assert.Equal(CharterQuotationStatus.Submitted, submitted.Status);
        Assert.Equal(CharterRequestStatus.QuotationSent, w.Db.CharterRequests.Single().Status);
        Assert.Equal(9000m, submitted.Costs.TotalRentalCost);
        Assert.Equal(9150m, submitted.Costs.EstimatedTotalCost);
        Assert.True(submitted.ValidUntil > DateTime.UtcNow);

        var booking = await w.Quotations.AcceptAsync(s.Client, requested.Id, Ct);
        Assert.Equal(CharterBookingStatus.PendingConfirmation, booking.Status);
        Assert.Equal(9150m, booking.EstimatedTotalCost);
        Assert.Equal(TestWorld.Start, booking.StartDate);
        Assert.Equal(TestWorld.Start.AddDays(10), booking.EndDate);
        Assert.Equal(CharterRequestStatus.Accepted, w.Db.CharterRequests.Single().Status);

        var actor = BookingActor.ForCompany(s.Company.OwnerUserId, s.Company.Id);
        var confirmed = await w.Bookings.ConfirmAsync(actor, booking.Id, Ct);
        Assert.Equal(CharterBookingStatus.Confirmed, confirmed.Status);

        // Cannot start before the start date.
        await Assert.ThrowsAsync<CharterException>(() => w.Bookings.StartAsync(actor, booking.Id, Ct));
        var entity = w.Db.CharterBookings.Single();
        entity.StartDate = DateTime.UtcNow.Date;
        w.Db.SaveChanges();

        Assert.Equal(CharterBookingStatus.InProgress, (await w.Bookings.StartAsync(actor, booking.Id, Ct)).Status);
        Assert.Equal(CharterBookingStatus.Completed, (await w.Bookings.CompleteAsync(actor, booking.Id, Ct)).Status);
        Assert.Equal(CharterRequestStatus.Completed, w.Db.CharterRequests.Single().Status);

        Assert.Equal(
            ["request-submitted", "match-found", "quotation-requested", "quotation-submitted", "quotation-accepted", "booking-confirmed", "booking-started", "booking-completed"],
            w.Notifier.Events);
    }

    [Fact]
    public async Task CannotAccept_AQuotationTheCompanyHasNotAnsweredYet()
    {
        using var w = new TestWorld();
        var s = await Matched(w);
        var q = await Request(s);

        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.AcceptAsync(s.Client, q.Id, Ct));
    }

    [Fact]
    public async Task CounterOffer_GoesBackToTheCompany_AndTheAgreedPriceIsBooked()
    {
        using var w = new TestWorld();
        var s = await Matched(w);
        var q = await Submit(s, (await Request(s)).Id, rate: 900);
        var offer = new CounterOfferRequest { DailyRate = 800, MobilizationCost = 100, DemobilizationCost = 50, Notes = " best price " };

        var countered = await w.Quotations.CounterAsync(s.Client, q.Id, offer, Ct);

        Assert.Equal(CharterQuotationStatus.Requested, countered.Status);
        Assert.Equal(9150m, countered.Costs.EstimatedTotalCost); // the company's own quotation is untouched
        Assert.Equal(8150m, countered.CounterOffer!.Costs.EstimatedTotalCost);
        Assert.Equal("best price", countered.CounterOffer.Notes);
        Assert.True(countered.CounterOffer.Pending);
        Assert.Equal(CharterRequestStatus.QuotationRequested, w.Db.CharterRequests.Single().Status);
        Assert.Equal("counter-offer", w.Notifier.Events[^1]);

        // It is the company's turn: the client can neither book nor counter again until it answers.
        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.AcceptAsync(s.Client, q.Id, Ct));
        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.CounterAsync(s.Client, q.Id, offer, Ct));

        var agreed = await Submit(s, q.Id, rate: 800);
        Assert.False(agreed.CounterOffer!.Pending);
        Assert.Equal(8150m, (await w.Quotations.AcceptAsync(s.Client, q.Id, Ct)).EstimatedTotalCost);
    }

    [Fact]
    public async Task CounterOffer_IsOnlyForTheClientsOwnLiveQuotation_AtADifferentPrice()
    {
        using var w = new TestWorld();
        var s = await Matched(w);
        var id = (await Request(s)).Id;
        CounterOfferRequest Offer(decimal rate) => new() { DailyRate = rate, MobilizationCost = 100, DemobilizationCost = 50 };

        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.CounterAsync(s.Client, id, Offer(800), Ct)); // not quoted yet
        await Submit(s, id, rate: 900);
        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.CounterAsync(Guid.NewGuid(), id, Offer(800), Ct)); // someone else's
        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.CounterAsync(s.Client, id, Offer(0), Ct));
        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.CounterAsync(s.Client, id, Offer(900), Ct)); // same price
        w.Db.CharterQuotations.Single().ValidUntil = DateTime.UtcNow.AddMinutes(-1);
        w.Db.SaveChanges();
        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.CounterAsync(s.Client, id, Offer(800), Ct)); // expired
        Assert.DoesNotContain("counter-offer", w.Notifier.Events);
    }

    [Fact]
    public async Task ExpiredQuotation_CannotBeAccepted_AndReadsAsExpired()
    {
        using var w = new TestWorld();
        var s = await Matched(w);
        var q = await Submit(s, (await Request(s)).Id);
        w.Db.CharterQuotations.Single().ValidUntil = DateTime.UtcNow.AddMinutes(-1);
        w.Db.SaveChanges();

        var ex = await Assert.ThrowsAsync<CharterException>(() => w.Quotations.AcceptAsync(s.Client, q.Id, Ct));

        Assert.Contains("expired", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(CharterQuotationStatus.Expired, (await w.Quotations.GetForClientAsync(s.Client, q.Id, Ct)).Status);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(-5, 0, 0)]
    [InlineData(100, -1, 0)]
    [InlineData(100, 0, -1)]
    public async Task QuotationWithInvalidAmounts_IsRejected(double rate, double mob, double demob)
    {
        using var w = new TestWorld();
        var s = await Matched(w);
        var q = await Request(s);

        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.SubmitAsync(s.Company, q.Id,
            new SubmitQuotationRequest { DailyRate = (decimal)rate, MobilizationCost = (decimal)mob, DemobilizationCost = (decimal)demob }, Ct));
    }

    [Fact]
    public async Task SecondQuotationRequestForTheSameVessel_IsRejected()
    {
        using var w = new TestWorld();
        var s = await Matched(w);
        await Request(s);

        await Assert.ThrowsAsync<CharterException>(() => Request(s));
    }

    [Fact]
    public async Task AcceptingOneQuotation_WithdrawsTheOthers()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        w.AddVessel(company, "A", daily: 900);
        w.AddVessel(company, "B", daily: 1000);
        var client = Guid.NewGuid();
        var request = await w.Requests.CreateAsync(client, w.NewRequest(), Ct);
        var qa = await w.Quotations.RequestAsync(client, request.Id, request.Matches![0].Id, Ct);
        var qb = await w.Quotations.RequestAsync(client, request.Id, request.Matches![1].Id, Ct);
        await w.Quotations.SubmitAsync(company, qa.Id, new SubmitQuotationRequest { DailyRate = 900 }, Ct);
        await w.Quotations.SubmitAsync(company, qb.Id, new SubmitQuotationRequest { DailyRate = 800 }, Ct);

        await w.Quotations.AcceptAsync(client, qb.Id, Ct);

        var all = await w.Quotations.ListForRequestAsync(client, request.Id, Ct);
        Assert.Equal(CharterQuotationStatus.Accepted, all.Single(q => q.Id == qb.Id).Status);
        Assert.Equal(CharterQuotationStatus.Withdrawn, all.Single(q => q.Id == qa.Id).Status);
        Assert.Equal(2, all.Count); // history is kept
    }

    [Fact]
    public async Task ClientRejectingTheOnlyQuotation_ReopensTheRequest_AndKeepsHistory()
    {
        using var w = new TestWorld();
        var s = await Matched(w);
        var q = await Submit(s, (await Request(s)).Id);

        var rejected = await w.Quotations.RejectAsync(s.Client, q.Id, "too expensive", Ct);

        Assert.Equal(CharterQuotationStatus.Rejected, rejected.Status);
        Assert.Equal(CharterRequestStatus.Matched, w.Db.CharterRequests.Single().Status);
        Assert.Single(await w.Quotations.ListForRequestAsync(s.Client, s.Request.Id, Ct));
        Assert.Contains("quotation-rejected", w.Notifier.Events);
    }

    [Fact]
    public async Task CompanyDeclining_ReopensTheRequest()
    {
        using var w = new TestWorld();
        var s = await Matched(w);
        var q = await Request(s);

        var declined = await w.Quotations.DeclineAsync(s.Company, q.Id, "no capacity", Ct);

        Assert.Equal(CharterQuotationStatus.Declined, declined.Status);
        Assert.Equal(CharterRequestStatus.Matched, w.Db.CharterRequests.Single().Status);
        Assert.Contains("quotation-declined", w.Notifier.Events); // tells the client...
        Assert.DoesNotContain("quotation-rejected", w.Notifier.Events); // ...not the company itself
    }

    // ---- conflicts ------------------------------------------------------------------------------------

    [Fact]
    public async Task TwoClientsCannotBothBookTheSameVesselForOverlappingDates()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        w.AddVessel(company, "Only One");
        var first = await Matched(w, name: "Only One");
        var second = await Matched(w, name: "Only One");
        var q1 = await Submit(first, (await Request(first)).Id);
        var q2 = await Submit(second, (await Request(second)).Id);

        await w.Quotations.AcceptAsync(first.Client, q1.Id, Ct);
        var ex = await Assert.ThrowsAsync<CharterException>(() => w.Quotations.AcceptAsync(second.Client, q2.Id, Ct));

        Assert.Equal(409, ex.StatusCode);
        Assert.Single(w.Db.CharterBookings);
    }

    [Fact]
    public async Task BackToBackBookings_AreAllowed()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        var vessel = w.AddVessel(company, "Only One");
        var client = Guid.NewGuid();
        var r1 = await w.Requests.CreateAsync(client, w.NewRequest(start: TestWorld.Start), Ct);
        var r2 = await w.Requests.CreateAsync(client, w.NewRequest(start: TestWorld.Start.AddDays(10)), Ct);
        var q1 = await w.Quotations.RequestAsync(client, r1.Id, r1.Matches![0].Id, Ct);
        var q2 = await w.Quotations.RequestAsync(client, r2.Id, r2.Matches![0].Id, Ct);
        await w.Quotations.SubmitAsync(company, q1.Id, new SubmitQuotationRequest { DailyRate = 100 }, Ct);
        await w.Quotations.SubmitAsync(company, q2.Id, new SubmitQuotationRequest { DailyRate = 100 }, Ct);

        await w.Quotations.AcceptAsync(client, q1.Id, Ct);
        await w.Quotations.AcceptAsync(client, q2.Id, Ct);

        Assert.Equal(2, w.Db.CharterBookings.Count(b => b.VesselId == vessel.Id));
    }

    [Fact]
    public async Task VesselTurnedToMaintenanceAfterQuoting_CannotBeBooked()
    {
        using var w = new TestWorld();
        var s = await Matched(w);
        var q = await Submit(s, (await Request(s)).Id);
        s.Vessel.Status = VesselStatus.Maintenance;
        w.Db.SaveChanges();

        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.AcceptAsync(s.Client, q.Id, Ct));
        Assert.Empty(w.Db.CharterBookings);
    }

    [Fact]
    public async Task CannotCancelARequestThatHasALiveBooking()
    {
        using var w = new TestWorld();
        var s = await Matched(w);
        var q = await Submit(s, (await Request(s)).Id);
        await w.Quotations.AcceptAsync(s.Client, q.Id, Ct);

        await Assert.ThrowsAsync<CharterException>(() => w.Requests.CancelAsync(s.Client, s.Request.Id, Ct));
    }

    // ---- cancellation ---------------------------------------------------------------------------------

    private static async Task<(Scenario S, CharterBookingDto Booking)> Booked(TestWorld w)
    {
        var s = await Matched(w);
        var q = await Submit(s, (await Request(s)).Id);
        return (s, await w.Quotations.AcceptAsync(s.Client, q.Id, Ct));
    }

    [Fact]
    public async Task ClientCancellingEarly_PaysNothing_AndEndsTheRequest()
    {
        using var w = new TestWorld();
        var (s, booking) = await Booked(w);

        var cancelled = await w.Bookings.CancelAsync(BookingActor.Client(s.Client), booking.Id, "plans changed", Ct);

        Assert.Equal(CharterBookingStatus.Cancelled, cancelled.Status);
        Assert.Equal(0m, cancelled.CancellationFee);
        Assert.Equal(CharterRequestStatus.Cancelled, w.Db.CharterRequests.Single().Status);
        Assert.Contains("booking-cancelled", w.Notifier.Events);
    }

    [Fact]
    public async Task ClientCancellingLate_PaysConfiguredPercentage()
    {
        using var w = new TestWorld();
        var (s, booking) = await Booked(w);
        w.Db.CharterBookings.Single().StartDate = DateTime.UtcNow.Date.AddDays(2);
        w.Db.SaveChanges();

        var cancelled = await w.Bookings.CancelAsync(BookingActor.Client(s.Client), booking.Id, null, Ct);

        Assert.Equal(CharterRules.Round(9150m * 25m / 100m), cancelled.CancellationFee); // default rules: 7 free days, 25% late fee
    }

    [Fact]
    public async Task CancellationRules_AreConfigurable()
    {
        using var w = new TestWorld();
        w.Db.SystemSettings.Add(new SystemSetting { Key = SettingKeys.FreeCancellationDays, Value = "60" });
        w.Db.SystemSettings.Add(new SystemSetting { Key = SettingKeys.LateCancellationFeePercent, Value = "50" });
        w.Db.SaveChanges();
        var (s, booking) = await Booked(w);

        var cancelled = await w.Bookings.CancelAsync(BookingActor.Client(s.Client), booking.Id, null, Ct);

        Assert.Equal(CharterRules.Round(9150m * 50m / 100m), cancelled.CancellationFee); // start is 30 days out, free window is 60
    }

    [Fact]
    public async Task CompanyCancelling_NeverChargesTheClient_AndLetsTheClientPickAgain()
    {
        using var w = new TestWorld();
        var (s, booking) = await Booked(w);
        w.Db.CharterBookings.Single().StartDate = DateTime.UtcNow.Date.AddDays(1);
        w.Db.SaveChanges();

        var cancelled = await w.Bookings.CancelAsync(BookingActor.ForCompany(s.Company.OwnerUserId, s.Company.Id), booking.Id, "breakdown", Ct);

        Assert.Equal(0m, cancelled.CancellationFee);
        Assert.Equal(CharterRequestStatus.Matched, w.Db.CharterRequests.Single().Status);
    }

    [Fact]
    public async Task CancelledBooking_FreesTheVesselForOthers()
    {
        using var w = new TestWorld();
        var (s, booking) = await Booked(w);
        await w.Bookings.CancelAsync(BookingActor.Client(s.Client), booking.Id, null, Ct);

        var ranked = await w.Matching.RankAsync("Red Sea", "Supply Boat", 10, 500, TestWorld.Start, Ct);

        Assert.Single(ranked);
    }

    [Fact]
    public async Task CompletedOrCancelledBookings_CannotBeCancelledAgain()
    {
        using var w = new TestWorld();
        var (s, booking) = await Booked(w);
        await w.Bookings.CancelAsync(BookingActor.Client(s.Client), booking.Id, null, Ct);

        await Assert.ThrowsAsync<CharterException>(() => w.Bookings.CancelAsync(BookingActor.Client(s.Client), booking.Id, null, Ct));
    }

    [Fact]
    public async Task OwnVessels_AreNeverMatchedOrQuoted_EvenWhenTheyWouldTakeEveryPlace()
    {
        using var w = new TestWorld();
        var mine = w.AddCompany("Mine");
        for (var i = 0; i < 3; i++) w.AddVessel(mine, $"Mine {i}", daily: 100);
        var other = w.AddVessel(w.AddCompany("Other"), "Other", daily: 5000);

        var ranked = await w.Matching.RankAsync("Red Sea", "Supply Boat", 10, 500, TestWorld.Start, Ct, mine.OwnerUserId);
        Assert.Equal(other.Id, Assert.Single(ranked).Vessel.Id);

        var request = await w.Requests.CreateAsync(mine.OwnerUserId, new CreateCharterRequestRequest
        {
            Area = "Red Sea", VesselType = "Supply Boat", DurationDays = 10, RequiredCapacity = 500, StartDate = TestWorld.Start, Submit = true,
        }, Ct);
        var match = Assert.Single(request.Matches!);
        Assert.Equal(other.Id, match.Vessel!.Id);

        // The vessel changed hands after the match was made.
        w.Db.CharterMatchResults.Single().CompanyId = mine.Id;
        w.Db.SaveChanges();
        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.RequestAsync(mine.OwnerUserId, request.Id, match.Id, Ct));
    }

    // ---- authorization / data isolation -----------------------------------------------------------------

    [Fact]
    public async Task OtherClients_CannotSeeOrActOnSomeoneElsesQuotationsAndBookings()
    {
        using var w = new TestWorld();
        var (s, booking) = await Booked(w);
        var stranger = Guid.NewGuid();
        var quotationId = w.Db.CharterQuotations.Single().Id;

        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.GetForClientAsync(stranger, quotationId, Ct));
        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.ListForRequestAsync(stranger, s.Request.Id, Ct));
        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.RejectAsync(stranger, quotationId, null, Ct));
        await Assert.ThrowsAsync<CharterException>(() => w.Bookings.GetAsync(BookingActor.Client(stranger), booking.Id, Ct));
        await Assert.ThrowsAsync<CharterException>(() => w.Bookings.CancelAsync(BookingActor.Client(stranger), booking.Id, null, Ct));
        Assert.Empty((await w.Bookings.ListAsync(BookingActor.Client(stranger), null, 1, 50, Ct)).Items);
    }

    [Fact]
    public async Task OtherCompanies_CannotSeeOrActOnSomeoneElsesQuotationsBookingsOrVessels()
    {
        using var w = new TestWorld();
        var (s, booking) = await Booked(w);
        var rival = w.AddCompany("Rival Marine");
        var rivalActor = BookingActor.ForCompany(rival.OwnerUserId, rival.Id);
        var quotationId = w.Db.CharterQuotations.Single().Id;

        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.GetForCompanyAsync(rival, quotationId, Ct));
        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.SubmitAsync(rival, quotationId, new SubmitQuotationRequest { DailyRate = 1 }, Ct));
        await Assert.ThrowsAsync<CharterException>(() => w.Quotations.DeclineAsync(rival, quotationId, null, Ct));
        await Assert.ThrowsAsync<CharterException>(() => w.Bookings.GetAsync(rivalActor, booking.Id, Ct));
        await Assert.ThrowsAsync<CharterException>(() => w.Bookings.ConfirmAsync(rivalActor, booking.Id, Ct));
        await Assert.ThrowsAsync<CharterException>(() => w.Bookings.CancelAsync(rivalActor, booking.Id, null, Ct));
        await Assert.ThrowsAsync<CharterException>(() => w.Vessels.UpdateAsync(rival, s.Vessel.Id, new SaveVesselRequest { DailyRate = 1 }, Ct));
        await Assert.ThrowsAsync<CharterException>(() => w.Vessels.DeactivateAsync(rival, s.Vessel.Id, Ct));
        Assert.Empty((await w.Quotations.ListForCompanyAsync(rival, null, 1, 50, Ct)).Items);
        Assert.Empty((await w.Vessels.ListForCompanyAsync(rival, 1, 50, Ct)).Items);
    }

    [Fact]
    public async Task ClientCannotRunCompanyOnlyBookingActions()
    {
        using var w = new TestWorld();
        var (s, booking) = await Booked(w);

        await Assert.ThrowsAsync<CharterException>(() => w.Bookings.ConfirmAsync(BookingActor.Client(s.Client), booking.Id, Ct));
        await Assert.ThrowsAsync<CharterException>(() => w.Bookings.CompleteAsync(BookingActor.Client(s.Client), booking.Id, Ct));
    }

    [Fact]
    public async Task Admin_SeesEverything()
    {
        using var w = new TestWorld();
        var (_, booking) = await Booked(w);
        var admin = BookingActor.Admin(Guid.NewGuid());

        Assert.Single((await w.Bookings.ListAsync(admin, null, 1, 50, Ct)).Items);
        Assert.Equal(booking.Id, (await w.Bookings.GetAsync(admin, booking.Id, Ct)).Id);
        Assert.Equal(CharterBookingStatus.Confirmed, (await w.Bookings.ConfirmAsync(admin, booking.Id, Ct)).Status);
    }
}

public class CharterVesselManagementTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static SaveVesselRequest Valid() => new()
    {
        Name = "MV Atlas", VesselType = "Tugboat", Capacity = 800, OperatingArea = "Red Sea",
        DailyRate = 1500, MobilizationCost = 300, DemobilizationCost = 200, ImoNumber = "9123456", Mmsi = "622123456",
    };

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("12345")]
    public async Task NewVessel_NeedsAValidMmsi(string? mmsi)
    {
        using var w = new TestWorld();
        var r = Valid();
        r.Mmsi = mmsi;

        var ex = await Assert.ThrowsAsync<CharterException>(() => w.Vessels.CreateAsync(w.AddCompany(), r, Ct));
        Assert.Contains("MMSI", ex.Message);
        Assert.Empty(w.Db.Vessels);
    }

    [Fact]
    public async Task NewVessel_StartsPendingApproval_AndIsNotMatched()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();

        var vessel = await w.Vessels.CreateAsync(company, Valid(), Ct);

        Assert.Equal(ApprovalState.Pending, vessel.ApprovalStatus);
        Assert.Equal("Available", vessel.Status);
        Assert.Empty(await w.Matching.RankAsync("Red Sea", "Tugboat", 5, 100, TestWorld.Start, Ct));

        w.Db.Vessels.Single().ApprovalStatus = ApprovalState.Approved;
        w.Db.SaveChanges();
        Assert.Single(await w.Matching.RankAsync("Red Sea", "Tugboat", 5, 100, TestWorld.Start, Ct));
    }

    [Fact]
    public async Task Admin_ApprovalControlsMarketplaceVisibility()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        var vessel = await w.Vessels.CreateAsync(company, Valid(), Ct);
        var admin = new CharterAdminService(w.Db, w.Settings, w.Vessels, w.Notifier);

        Assert.Empty((await w.Vessels.SearchPublicAsync(new VesselSearch(null, null, null, null, null, null, null, 1, 20), Ct)).Items);

        await admin.SetVesselApprovalAsync(vessel.Id, true, Ct);
        Assert.Single((await w.Vessels.SearchPublicAsync(new VesselSearch(null, null, null, null, null, null, null, 1, 20), Ct)).Items);

        await admin.SetVesselApprovalAsync(vessel.Id, false, Ct);
        Assert.Empty((await w.Vessels.SearchPublicAsync(new VesselSearch(null, null, null, null, null, null, null, 1, 20), Ct)).Items);
        Assert.Equal(["vessel-reviewed", "vessel-reviewed"], w.Notifier.Events);

        await admin.SetCompanyApprovalAsync(company.Id, false, "no docs", Ct);
        Assert.Equal("company-reviewed", w.Notifier.Events[^1]);
    }

    [Theory]
    [InlineData("Name", "")]
    [InlineData("VesselType", "Bulk")]
    [InlineData("Capacity", "-1")]
    [InlineData("ImoNumber", "120244")]
    [InlineData("OperatingArea", "Atlantis")]
    [InlineData("DailyRate", "0")]
    [InlineData("MobilizationCost", "-1")]
    [InlineData("DemobilizationCost", "-1")]
    [InlineData("Status", "Sunk")]
    public async Task InvalidVesselData_IsRejected(string field, string value)
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        var r = Valid();
        switch (field)
        {
            case "Name": r.Name = value; break;
            case "VesselType": r.VesselType = value; break;
            case "Capacity": r.Capacity = double.Parse(value); break;
            case "ImoNumber": r.ImoNumber = value; break;
            case "OperatingArea": r.OperatingArea = value; break;
            case "DailyRate": r.DailyRate = decimal.Parse(value); break;
            case "MobilizationCost": r.MobilizationCost = decimal.Parse(value); break;
            case "DemobilizationCost": r.DemobilizationCost = decimal.Parse(value); break;
            case "Status": r.Status = value; break;
        }

        await Assert.ThrowsAsync<CharterException>(() => w.Vessels.CreateAsync(company, r, Ct));
        Assert.Empty(w.Db.Vessels);
    }

    [Fact]
    public async Task EditingAReviewedVessel_NeedsApprovalAgain_EveryTime()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        var id = (await w.Vessels.CreateAsync(company, Valid(), Ct)).Id;
        var admin = new CharterAdminService(w.Db, w.Settings, w.Vessels, w.Notifier);

        foreach (var rate in new[] { 1600m, 1700m })
        {
            await admin.SetVesselApprovalAsync(id, true, Ct);
            var r = Valid();
            r.DailyRate = rate;
            Assert.Equal(ApprovalState.Pending, (await w.Vessels.UpdateAsync(company, id, r, Ct)).ApprovalStatus);
            // Still pending: a second save does not notify the administrators again.
            r.Notes = $"rate {rate}";
            await w.Vessels.UpdateAsync(company, id, r, Ct);
        }

        Assert.Equal(["vessel-reviewed", "vessel-edited", "vessel-reviewed", "vessel-edited"], w.Notifier.Events);
    }

    [Fact]
    public async Task AvailabilityPortOrUnchangedSave_KeepsApproval()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        var id = (await w.Vessels.CreateAsync(company, Valid(), Ct)).Id;
        await new CharterAdminService(w.Db, w.Settings, w.Vessels, w.Notifier).SetVesselApprovalAsync(id, true, Ct);

        var r = Valid();
        r.FlagCountry = "";
        r.Notes = "";
        r.Status = "Busy";
        r.CurrentPort = "Suez";

        Assert.Equal(ApprovalState.Approved, (await w.Vessels.UpdateAsync(company, id, r, Ct)).ApprovalStatus);
        Assert.DoesNotContain("vessel-edited", w.Notifier.Events);
    }

    [Fact]
    public async Task Tonnage_IsOptional_ForVesselsAndRequests()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        var r = Valid();
        r.Capacity = null;
        var vessel = await w.Vessels.CreateAsync(company, r, Ct);
        w.Db.Vessels.Single().ApprovalStatus = ApprovalState.Approved;
        w.Db.SaveChanges();

        var request = await w.Requests.CreateAsync(Guid.NewGuid(), w.NewRequest(type: "Tugboat", capacity: 0), Ct);

        Assert.Equal(vessel.Id, Assert.Single(request.Matches!).Vessel!.Id);
        // A client who does ask for a minimum is never offered a vessel with no tonnage on file.
        Assert.Empty(await w.Matching.RankAsync("Red Sea", "Tugboat", 5, 100, TestWorld.Start, Ct));
    }

    [Fact]
    public void TugWithOnlyKw_ShowsItsPowerInHp()
    {
        var specs = CharterSpecs.ForVessel("Tugboat", "{\"powerKw\":3600}");
        Assert.Equal(4828, specs["powerHp"].GetDouble());
        Assert.False(specs.ContainsKey("powerKw"));
        Assert.True(CharterSpecs.ForVessel("Supply Boat", "{\"powerKw\":3600}").ContainsKey("powerKw"));
    }

    [Fact]
    public async Task DuplicateImo_IsRejected()
    {
        using var w = new TestWorld();
        await w.Vessels.CreateAsync(w.AddCompany("A"), Valid(), Ct);

        var ex = await Assert.ThrowsAsync<CharterException>(() => w.Vessels.CreateAsync(w.AddCompany("B"), Valid(), Ct));
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task StatusUpdates_UseTheFourLabels()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        var vessel = await w.Vessels.CreateAsync(company, Valid(), Ct);

        foreach (var label in new[] { "Busy", "UnderMaintenance", "Inactive", "Available" })
        {
            var updated = await w.Vessels.UpdateAsync(company, vessel.Id, new SaveVesselRequest { Status = label }, Ct);
            Assert.Equal(label, updated.Status);
        }
    }

    [Fact]
    public async Task CannotDeactivateAVesselWithLiveBookings()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        var vessel = w.AddVessel(company);
        var client = Guid.NewGuid();
        var request = await w.Requests.CreateAsync(client, w.NewRequest(), Ct);
        var q = await w.Quotations.RequestAsync(client, request.Id, request.Matches![0].Id, Ct);
        await w.Quotations.SubmitAsync(company, q.Id, new SubmitQuotationRequest { DailyRate = 100 }, Ct);
        await w.Quotations.AcceptAsync(client, q.Id, Ct);

        var ex = await Assert.ThrowsAsync<CharterException>(() => w.Vessels.DeactivateAsync(company, vessel.Id, Ct));
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task AvailabilityWindows_CannotOverlap()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        var vessel = w.AddVessel(company);

        await w.Vessels.AddWindowAsync(company, vessel.Id, new SaveAvailabilityRequest { From = TestWorld.Start, To = TestWorld.Start.AddDays(10) }, Ct);

        await Assert.ThrowsAsync<CharterException>(() =>
            w.Vessels.AddWindowAsync(company, vessel.Id, new SaveAvailabilityRequest { From = TestWorld.Start.AddDays(5), To = TestWorld.Start.AddDays(20) }, Ct));
        await Assert.ThrowsAsync<CharterException>(() =>
            w.Vessels.AddWindowAsync(company, vessel.Id, new SaveAvailabilityRequest { From = TestWorld.Start.AddDays(30), To = TestWorld.Start.AddDays(20) }, Ct));
    }

    [Fact]
    public async Task Stats_CountVesselsRequestsQuotationsAndBookings()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        w.AddVessel(company, "A");
        w.AddVessel(company, "B", status: VesselStatus.Maintenance);
        w.AddVessel(company, "C", status: VesselStatus.Busy);
        w.AddVessel(company, "D", approval: ApprovalState.Pending);
        var client = Guid.NewGuid();
        var request = await w.Requests.CreateAsync(client, w.NewRequest(), Ct);
        var q = await w.Quotations.RequestAsync(client, request.Id, request.Matches![0].Id, Ct);
        var admin = new CharterAdminService(w.Db, w.Settings, w.Vessels, w.Notifier);

        var stats = await admin.GetStatsAsync(Ct);

        Assert.Equal(4, stats.TotalVessels);
        Assert.Equal(1, stats.AvailableVessels);    // only A: B is in maintenance, C busy, D not yet approved
        Assert.Equal(1, stats.BusyVessels);
        Assert.Equal(1, stats.UnderMaintenanceVessels);
        Assert.Equal(1, stats.PendingVesselApprovals);
        Assert.Equal(1, stats.PendingQuotations);
        Assert.Equal(1, stats.ActiveRequests);
        Assert.Equal(0, stats.ConfirmedBookings);
        Assert.NotNull(q);
    }
}
