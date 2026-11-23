using Seasbroker.Infrastructure.Persistence.Entities;
using Seasbroker.Modules.Charter.Application;

namespace Seasbroker.Modules.Charter.Tests;

public class CharterRulesTests
{
    [Fact]
    public void Costs_AreRentalPlusMobilizationAndDemobilization_AndShownSeparately()
    {
        var (rental, total) = CharterRules.ComputeCosts(dailyRate: 1250.50m, days: 10, mobilization: 3000m, demobilization: 1500m);

        Assert.Equal(12505.00m, rental);
        Assert.Equal(17005.00m, total);
    }

    [Fact]
    public void Costs_RoundToTwoDecimals()
    {
        var (rental, total) = CharterRules.ComputeCosts(333.333m, 3, 0m, 0m);

        Assert.Equal(1000.00m, rental);
        Assert.Equal(1000.00m, total);
    }

    [Theory]
    [InlineData(1, 5, 5, 10, false)]   // ends the day the next starts: no conflict
    [InlineData(5, 10, 1, 5, false)]   // starts the day the previous ends: no conflict
    [InlineData(1, 6, 5, 10, true)]
    [InlineData(1, 20, 5, 10, true)]   // contains
    [InlineData(5, 10, 1, 20, true)]   // contained
    public void Overlap_IsHalfOpen(int aStart, int aEnd, int bStart, int bEnd, bool expected)
    {
        var d = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(expected, CharterRules.Overlaps(d.AddDays(aStart), d.AddDays(aEnd), d.AddDays(bStart), d.AddDays(bEnd)));
    }

    [Fact]
    public void RequestLifecycle_AllowsForwardPath_AndBlocksSkippingOrReopening()
    {
        Assert.True(CharterRules.CanTransition(CharterRequestStatus.Draft, CharterRequestStatus.Submitted));
        Assert.True(CharterRules.CanTransition(CharterRequestStatus.Matched, CharterRequestStatus.QuotationRequested));
        Assert.True(CharterRules.CanTransition(CharterRequestStatus.QuotationRequested, CharterRequestStatus.QuotationSent));
        Assert.False(CharterRules.CanTransition(CharterRequestStatus.Matched, CharterRequestStatus.QuotationSent));
        Assert.True(CharterRules.CanTransition(CharterRequestStatus.QuotationSent, CharterRequestStatus.Accepted));
        Assert.False(CharterRules.CanTransition(CharterRequestStatus.Draft, CharterRequestStatus.Accepted));
        Assert.False(CharterRules.CanTransition(CharterRequestStatus.Completed, CharterRequestStatus.Cancelled));
        Assert.False(CharterRules.CanTransition(CharterRequestStatus.Cancelled, CharterRequestStatus.Submitted));
    }

    [Fact]
    public void BookingLifecycle_CompletedAndCancelledAreFinal()
    {
        Assert.True(CharterRules.CanTransitionBooking(CharterBookingStatus.PendingConfirmation, CharterBookingStatus.Confirmed));
        Assert.True(CharterRules.CanTransitionBooking(CharterBookingStatus.Confirmed, CharterBookingStatus.InProgress));
        Assert.False(CharterRules.CanTransitionBooking(CharterBookingStatus.InProgress, CharterBookingStatus.Cancelled));
        Assert.False(CharterRules.CanTransitionBooking(CharterBookingStatus.Completed, CharterBookingStatus.Cancelled));
        Assert.False(CharterRules.CanTransitionBooking(CharterBookingStatus.Cancelled, CharterBookingStatus.Confirmed));
    }

    [Fact]
    public void CancellationFee_IsFreeOutsideWindow_AndPercentageInside()
    {
        var now = new DateTime(2030, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var total = 10000m;

        Assert.Equal(0m, CharterRules.CancellationFee(now.AddDays(10), now, total, freeDaysBeforeStart: 7, lateFeePercent: 25m));
        Assert.Equal(0m, CharterRules.CancellationFee(now.AddDays(7), now, total, 7, 25m));
        Assert.Equal(2500m, CharterRules.CancellationFee(now.AddDays(3), now, total, 7, 25m));
    }

    [Fact]
    public void NormalizeDate_DropsTimeAndKeepsUtc()
    {
        var d = CharterRules.NormalizeDate(new DateTime(2030, 5, 3, 17, 45, 0, DateTimeKind.Utc));
        Assert.Equal(new DateTime(2030, 5, 3), d);
        Assert.Equal(DateTimeKind.Utc, d.Kind);
    }

    [Fact]
    public void StatusLabels_MapStoredActiveToAvailable_AndBack()
    {
        Assert.Equal("Available", VesselStatusLabels.ToLabel(VesselStatus.Active));
        Assert.Equal(VesselStatus.Active, VesselStatusLabels.ToStored("Available"));
        Assert.Equal("UnderMaintenance", VesselStatusLabels.ToLabel(VesselStatus.Maintenance));
        Assert.Null(VesselStatusLabels.ToStored("Nonsense"));
    }

    [Fact]
    public void Availability_UnapprovedOrUnavailableVesselsAreNeverAvailable()
    {
        var approved = new Company { ApprovalStatus = ApprovalState.Approved };
        var s = new DateTime(2030, 1, 1);
        var e = s.AddDays(5);
        var none = Array.Empty<(DateTime, DateTime)>();

        Assert.Null(VesselAvailabilityRules.Unavailable(new Vessel(), approved, s, e, none, []));
        Assert.Equal("UnderMaintenance", VesselAvailabilityRules.Unavailable(new Vessel { Status = VesselStatus.Maintenance }, approved, s, e, none, []));
        Assert.Equal("Busy", VesselAvailabilityRules.Unavailable(new Vessel { Status = VesselStatus.Busy }, approved, s, e, none, []));
        Assert.Equal("NotApproved", VesselAvailabilityRules.Unavailable(new Vessel { ApprovalStatus = ApprovalState.Pending }, approved, s, e, none, []));
        Assert.Equal("CompanyNotApproved", VesselAvailabilityRules.Unavailable(new Vessel(), new Company { ApprovalStatus = ApprovalState.Pending }, s, e, none, []));
        Assert.Equal("Busy", VesselAvailabilityRules.Unavailable(new Vessel(), approved, s, e, [(s.AddDays(2), s.AddDays(8))], []));
        Assert.Equal("OutsideAvailability", VesselAvailabilityRules.Unavailable(new Vessel(), approved, s, e, none, [(s.AddDays(1), s.AddDays(9))]));
        Assert.Null(VesselAvailabilityRules.Unavailable(new Vessel(), approved, s, e, none, [(s.AddDays(-1), s.AddDays(9))]));
    }
}
