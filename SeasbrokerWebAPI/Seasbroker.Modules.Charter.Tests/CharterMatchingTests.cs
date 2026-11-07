using Seasbroker.Infrastructure.Persistence.Entities;
using Seasbroker.Modules.Charter.Application;

namespace Seasbroker.Modules.Charter.Tests;

public class CharterMatchingTests
{
    private static Task<List<RankedVessel>> Rank(TestWorld w, string area = "Red Sea", string type = "Supply Boat", double capacity = 500, int days = 10) =>
        w.Matching.RankAsync(area, type, days, capacity, TestWorld.Start, CancellationToken.None);

    [Fact]
    public async Task ReturnsUpToThreeRanked_BestMatchFirst()
    {
        using var w = new TestWorld();
        var c = w.AddCompany();
        w.AddVessel(c, "Cheap", daily: 800);
        w.AddVessel(c, "Mid", daily: 1000);
        w.AddVessel(c, "Pricey", daily: 1500);
        w.AddVessel(c, "Priciest", daily: 3000);

        var result = await Rank(w);

        Assert.Equal(3, result.Count);
        Assert.Equal("Cheap", result[0].Vessel.Name);
        Assert.True(result[0].Score.TotalScore >= result[1].Score.TotalScore);
        Assert.True(result[1].Score.TotalScore >= result[2].Score.TotalScore);
        Assert.False(string.IsNullOrWhiteSpace(result[0].Score.Explanation));
    }

    [Fact]
    public async Task Costs_AreBrokenDownCorrectly()
    {
        using var w = new TestWorld();
        w.AddVessel(w.AddCompany(), daily: 1000, mob: 500, demob: 250);

        var costs = (await Rank(w, days: 10)).Single().Costs;

        Assert.Equal(1000m, costs.DailyRate);
        Assert.Equal(10, costs.DurationDays);
        Assert.Equal(10000m, costs.TotalRentalCost);
        Assert.Equal(500m, costs.MobilizationCost);
        Assert.Equal(250m, costs.DemobilizationCost);
        Assert.Equal(10750m, costs.EstimatedTotalCost);
        Assert.Equal("USD", costs.Currency);
    }

    [Fact]
    public async Task Currency_FollowsPlatformSetting()
    {
        using var w = new TestWorld();
        w.AddVessel(w.AddCompany());
        w.Db.SystemSettings.Add(new SystemSetting { Key = SettingKeys.Currency, Value = "eur" });
        w.Db.SaveChanges();

        Assert.Equal("EUR", (await Rank(w)).Single().Costs.Currency);
    }

    [Theory]
    [InlineData("maintenance")]
    [InlineData("inactive")]
    [InlineData("busy")]
    [InlineData("pendingVessel")]
    [InlineData("rejectedVessel")]
    [InlineData("pendingCompany")]
    [InlineData("tooSmall")]
    [InlineData("wrongType")]
    [InlineData("wrongArea")]
    [InlineData("noRate")]
    [InlineData("noArea")]
    public async Task NeverRecommends_VesselsThatFailMandatoryRules(string reason)
    {
        using var w = new TestWorld();
        var ok = w.AddCompany("Good Co");
        var good = w.AddVessel(ok, "Good");

        var bad = reason switch
        {
            "maintenance" => w.AddVessel(ok, "Bad", status: VesselStatus.Maintenance),
            "inactive" => w.AddVessel(ok, "Bad", status: VesselStatus.Inactive),
            "busy" => w.AddVessel(ok, "Bad", status: VesselStatus.Busy),
            "pendingVessel" => w.AddVessel(ok, "Bad", approval: ApprovalState.Pending),
            "rejectedVessel" => w.AddVessel(ok, "Bad", approval: ApprovalState.Rejected),
            "pendingCompany" => w.AddVessel(w.AddCompany("Pending Co", ApprovalState.Pending), "Bad"),
            "tooSmall" => w.AddVessel(ok, "Bad", capacity: 499),
            "wrongType" => w.AddVessel(ok, "Bad", type: CharterVesselTypes.Tugboat),
            "wrongArea" => w.AddVessel(ok, "Bad", area: "North Sea"),
            "noRate" => w.AddVessel(ok, "Bad"),
            _ => w.AddVessel(ok, "Bad"),
        };
        if (reason == "noRate") { bad.DailyRate = null; w.Db.SaveChanges(); }
        if (reason == "noArea") { bad.OperatingArea = null; w.Db.SaveChanges(); }

        var result = await Rank(w);

        Assert.Equal([good.Id], result.Select(r => r.Vessel.Id));
    }

    [Fact]
    public async Task CapacityExactlyEqualToRequirement_IsAccepted()
    {
        using var w = new TestWorld();
        w.AddVessel(w.AddCompany(), capacity: 500);

        Assert.Single(await Rank(w, capacity: 500));
    }

    [Fact]
    public async Task AnyType_ConsidersBothSupplyBoatsAndTugs()
    {
        using var w = new TestWorld();
        var c = w.AddCompany();
        w.AddVessel(c, "Supply", type: CharterVesselTypes.SupplyBoat);
        w.AddVessel(c, "Tug", type: CharterVesselTypes.Tugboat);

        var result = await Rank(w, type: CharterVesselTypes.Any);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task SameGroupArea_IsRecommended_ButRanksBelowExactArea()
    {
        using var w = new TestWorld();
        var c = w.AddCompany();
        w.AddVessel(c, "Neighbour", area: "Gulf of Suez", daily: 1000); // same "Middle East" group as Red Sea
        w.AddVessel(c, "Exact", area: "Red Sea", daily: 1000);

        var result = await Rank(w, area: "Red Sea");

        Assert.Equal(["Exact", "Neighbour"], result.Select(r => r.Vessel.Name));
    }

    [Fact]
    public async Task VesselBookedForOverlappingDates_IsExcluded_ButAvailableForOtherDates()
    {
        using var w = new TestWorld();
        var c = w.AddCompany();
        var vessel = w.AddVessel(c);
        BookingFor(w, vessel, c, TestWorld.Start.AddDays(5), TestWorld.Start.AddDays(15), CharterBookingStatus.Confirmed);

        Assert.Empty(await Rank(w)); // 10-day charter from Start overlaps days 5-15

        var later = await w.Matching.RankAsync("Red Sea", "Supply Boat", 10, 500, TestWorld.Start.AddDays(15), CancellationToken.None);
        Assert.Single(later); // starts the day the other ends
    }

    [Fact]
    public async Task FutureBooking_DoesNotMakeVesselPermanentlyBusy()
    {
        using var w = new TestWorld();
        var c = w.AddCompany();
        var vessel = w.AddVessel(c);
        BookingFor(w, vessel, c, TestWorld.Start.AddDays(100), TestWorld.Start.AddDays(110), CharterBookingStatus.Confirmed);

        var stored = await w.Vessels.GetPublicAsync(vessel.Id, null, null, CancellationToken.None);
        var overlapping = await w.Vessels.GetPublicAsync(vessel.Id, TestWorld.Start.AddDays(102), 3, CancellationToken.None);
        var elsewhere = await w.Vessels.GetPublicAsync(vessel.Id, TestWorld.Start, 3, CancellationToken.None);

        Assert.Equal("Available", stored.Status);
        Assert.Equal("Busy", overlapping.AvailabilityStatus);
        Assert.Equal("Available", elsewhere.AvailabilityStatus);
    }

    [Fact]
    public async Task CancelledBooking_DoesNotBlockTheVessel()
    {
        using var w = new TestWorld();
        var c = w.AddCompany();
        var vessel = w.AddVessel(c);
        BookingFor(w, vessel, c, TestWorld.Start, TestWorld.Start.AddDays(10), CharterBookingStatus.Cancelled);

        Assert.Single(await Rank(w));
    }

    [Fact]
    public async Task DeclaredAvailabilityWindows_MustCoverTheWholeCharter()
    {
        using var w = new TestWorld();
        var c = w.AddCompany();
        var vessel = w.AddVessel(c);
        w.Db.VesselAvailabilities.Add(new VesselAvailability
        {
            VesselId = vessel.Id, AvailableFrom = TestWorld.Start.AddDays(2), AvailableTo = TestWorld.Start.AddDays(40), OpenPort = "Red Sea",
        });
        w.Db.SaveChanges();

        Assert.Empty(await Rank(w));                                                    // starts before the window
        Assert.Single(await w.Matching.RankAsync("Red Sea", "Supply Boat", 10, 500, TestWorld.Start.AddDays(5), CancellationToken.None));
    }

    [Fact]
    public async Task ReliabilityHistory_AffectsRanking_WhenOtherFactorsAreEqual()
    {
        using var w = new TestWorld();
        var reliable = w.AddCompany("Reliable");
        var flaky = w.AddCompany("Flaky");
        w.AddVessel(flaky, "FlakyBoat");
        var good = w.AddVessel(reliable, "GoodBoat");

        BookingFor(w, good, reliable, TestWorld.Start.AddDays(-100), TestWorld.Start.AddDays(-90), CharterBookingStatus.Completed);
        var flakyVessel = w.Db.Vessels.First(v => v.Name == "FlakyBoat");
        var cancelled = BookingFor(w, flakyVessel, flaky, TestWorld.Start.AddDays(-100), TestWorld.Start.AddDays(-90), CharterBookingStatus.Cancelled);
        cancelled.CancelledBy = flaky.OwnerUserId;
        w.Db.SaveChanges();

        var result = await Rank(w);

        Assert.Equal("GoodBoat", result[0].Vessel.Name);
    }

    [Fact]
    public async Task ClientCancellingABooking_DoesNotCountAgainstTheCompany()
    {
        using var w = new TestWorld();
        var c = w.AddCompany();
        var vessel = w.AddVessel(c);
        var cancelled = BookingFor(w, vessel, c, TestWorld.Start.AddDays(-100), TestWorld.Start.AddDays(-90), CharterBookingStatus.Cancelled);
        cancelled.CancelledBy = Guid.NewGuid(); // the client
        w.Db.SaveChanges();

        var score = (await Rank(w)).Single().Score.Breakdown[Seasbroker.Modules.Matching.Application.Engine.CharterCriteria.Reliability];

        Assert.True(score > 0);
        Assert.Equal(9m, score); // neutral 0.6 x default weight 15
    }

    [Fact]
    public async Task ConfiguredWeights_ChangeTheRanking()
    {
        using var w = new TestWorld();
        var c = w.AddCompany();
        w.AddVessel(c, "Exact-Pricey", area: "Red Sea", daily: 1100);
        w.AddVessel(c, "Neighbour-Cheap", area: "Gulf of Suez", daily: 500);

        Assert.Equal("Exact-Pricey", (await Rank(w))[0].Vessel.Name); // default: area weighs 35, price 30 -> exact wins

        w.Db.MatchingRules.Add(new MatchingRule { Name = "p", Criterion = "CharterPrice", Weight = 95, IsActive = true });
        w.Db.SaveChanges();

        Assert.Equal("Neighbour-Cheap", (await Rank(w))[0].Vessel.Name);
    }

    [Fact]
    public async Task MinScoreSetting_FiltersWeakMatches()
    {
        using var w = new TestWorld();
        w.AddVessel(w.AddCompany());
        w.Db.SystemSettings.Add(new SystemSetting { Key = SettingKeys.MinScore, Value = "99.99" });
        w.Db.SaveChanges();

        Assert.Empty(await Rank(w)); // a perfect score of 100 is impossible: neutral reliability caps it below
    }

    private static CharterBooking BookingFor(TestWorld w, Vessel vessel, Company company, DateTime start, DateTime end, string status)
    {
        var request = new CharterRequest
        {
            ReferenceNumber = $"CH-{Guid.NewGuid():N}"[..20], ClientUserId = Guid.NewGuid(), Area = "Red Sea",
            DurationDays = (int)(end - start).TotalDays, RequiredCapacity = 1, StartDate = start, Status = CharterRequestStatus.Accepted,
        };
        var quotation = new CharterQuotation
        {
            CharterRequestId = request.Id, VesselId = vessel.Id, CompanyId = company.Id, Status = CharterQuotationStatus.Accepted, Currency = "USD",
        };
        var booking = new CharterBooking
        {
            ReferenceNumber = $"BK-{Guid.NewGuid():N}"[..20], CharterRequestId = request.Id, QuotationId = quotation.Id,
            VesselId = vessel.Id, CompanyId = company.Id, ClientUserId = request.ClientUserId, StartDate = start, EndDate = end,
            Status = status, Currency = "USD",
        };
        w.Db.CharterRequests.Add(request);
        w.Db.CharterQuotations.Add(quotation);
        w.Db.CharterBookings.Add(booking);
        w.Db.SaveChanges();
        return booking;
    }
}

public class CharterStatusDisplayTests
{
    [Fact]
    public async Task PendingVessel_IsNotShownAsInactive()
    {
        using var w = new TestWorld();
        var vessel = w.AddVessel(w.AddCompany(), approval: Seasbroker.Infrastructure.Persistence.Entities.ApprovalState.Pending);

        var dtos = await w.Vessels.MapAsync([vessel], TestWorld.Start, TestWorld.Start.AddDays(3), CancellationToken.None);

        Assert.Equal("Available", dtos[0].AvailabilityStatus); // its own status, not "Inactive"
        Assert.Equal("Pending", dtos[0].ApprovalStatus);
    }

    [Fact]
    public async Task MatchResults_CarryTheirRequestReference()
    {
        using var w = new TestWorld();
        w.AddVessel(w.AddCompany());
        var request = await w.Requests.CreateAsync(Guid.NewGuid(), w.NewRequest(), CancellationToken.None);

        var matches = await w.Requests.ListMatchesAsync(null, 10, CancellationToken.None);

        Assert.Equal(request.ReferenceNumber, matches.Single().RequestReference);
    }
}
