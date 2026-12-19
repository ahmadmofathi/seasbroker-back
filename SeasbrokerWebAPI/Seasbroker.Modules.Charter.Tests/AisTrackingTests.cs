using Seasbroker.Modules.Charter.Application;
using Seasbroker.Modules.Charter.Application.Ais;

namespace Seasbroker.Modules.Charter.Tests;

/// <summary>Live vessel positions from AISstream.io.</summary>
public class AisTrackingTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly DateTime Now = new(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc);

    // Shape of a real AISstream message (https://aisstream.io/documentation).
    private static string Report(string type = "PositionReport", long mmsi = 622123456, double lat = 31.19, double lon = 29.87,
        double sog = 8.4, double cog = 271.5, string time = "2026-12-19 09:58:12.123456789 +0000 UTC", bool valid = true) => FormattableString.Invariant($$$"""
        {"Message":{"{{{type}}}":{"Cog":{{{cog}}},"Sog":{{{sog}}},"Latitude":{{{lat}}},"Longitude":{{{lon}}},"UserID":{{{mmsi}}},"Valid":{{{(valid ? "true" : "false")}}}}},
         "MessageType":"{{{type}}}","MetaData":{"MMSI":{{{mmsi}}},"ShipName":"TEST","latitude":{{{lat}}},"longitude":{{{lon}}},"time_utc":"{{{time}}}"}}
        """);

    [Fact]
    public void Parser_ReadsAPositionReport()
    {
        var p = AisMessageParser.TryParse(Report(), Now);

        Assert.NotNull(p);
        Assert.Equal("622123456", p.Mmsi);
        Assert.Equal(31.19, p.Latitude);
        Assert.Equal(29.87, p.Longitude);
        Assert.Equal(8.4, p.SpeedKnots);
        Assert.Equal(271.5, p.CourseDegrees);
        Assert.Equal(new DateTime(2026, 12, 19, 9, 58, 12, DateTimeKind.Utc), p.AtUtc);
    }

    [Fact]
    public void Parser_ReadsClassBReports_AndDropsNotAvailableSpeedAndCourse()
    {
        var p = AisMessageParser.TryParse(Report("StandardClassBPositionReport", sog: 102.3, cog: 360), Now);

        Assert.NotNull(p);
        Assert.Null(p.SpeedKnots);
        Assert.Null(p.CourseDegrees);
    }

    [Theory]
    [InlineData(91, 29.87)]   // latitude not available
    [InlineData(31.19, 181)]  // longitude not available
    [InlineData(0, 0)]        // no fix
    public void Parser_IgnoresUnusablePositions(double lat, double lon) =>
        Assert.Null(AisMessageParser.TryParse(Report(lat: lat, lon: lon), Now));

    [Fact]
    public void Parser_IgnoresInvalidReports_OtherTypes_AndGarbage()
    {
        Assert.Null(AisMessageParser.TryParse(Report(valid: false), Now));
        Assert.Null(AisMessageParser.TryParse("""{"MessageType":"ShipStaticData","Message":{"ShipStaticData":{}}}""", Now));
        Assert.Null(AisMessageParser.TryParse("not json", Now));
    }

    [Fact]
    public void Parser_FallsBackToReceiveTime_WhenTheReportHasNone() =>
        Assert.Equal(Now, AisMessageParser.TryParse(Report(time: "?"), Now)!.AtUtc);

    [Fact]
    public void Parser_ReadsSubscriptionErrors() =>
        Assert.Equal("Api Key Is Not Valid", AisMessageParser.TryReadError("""{"error":"Api Key Is Not Valid"}"""));

    [Fact]
    public void PortLocator_FindsTheNearestPort()
    {
        var port = PortLocator.Nearest(31.20, 29.88); // Alexandria harbour

        Assert.NotNull(port);
        Assert.Contains("Alexandria", port.Name);
        Assert.True(port.DistanceKm <= AisPositionWriter.InPortRadiusKm);
    }

    [Fact]
    public async Task Writer_SavesPosition_AndMovesCurrentPort_WhenInPort()
    {
        using var w = new TestWorld();
        var vessel = w.AddVessel(w.AddCompany());
        vessel.Mmsi = "622123456";
        w.Db.SaveChanges();

        var updated = await AisPositionWriter.ApplyAsync(w.Db, [AisMessageParser.TryParse(Report(lat: 31.20, lon: 29.88), Now)!], Ct);

        Assert.Equal(1, updated);
        Assert.Equal(31.20, vessel.Latitude);
        Assert.Equal(29.88, vessel.Longitude);
        Assert.Equal(8.4, vessel.SpeedKnots);
        Assert.NotNull(vessel.PositionAt);
        Assert.Contains("Alexandria", vessel.CurrentPort);
    }

    [Fact]
    public async Task Writer_KeepsCurrentPort_AtSea_AndIgnoresOlderReports()
    {
        using var w = new TestWorld();
        var vessel = w.AddVessel(w.AddCompany(), area: "Red Sea");
        vessel.Mmsi = "622123456";
        w.Db.SaveChanges();

        var atSea = new AisPosition("622123456", 33.5, 28.0, 10, 45, Now);
        await AisPositionWriter.ApplyAsync(w.Db, [atSea], Ct);
        Assert.Equal("Red Sea", vessel.CurrentPort);
        Assert.Equal(33.5, vessel.Latitude);

        var older = atSea with { Latitude = 34.0, AtUtc = Now.AddMinutes(-5) };
        Assert.Equal(0, await AisPositionWriter.ApplyAsync(w.Db, [older], Ct));
        Assert.Equal(33.5, vessel.Latitude);
    }

    [Fact]
    public async Task Writer_IgnoresUnknownVessels()
    {
        using var w = new TestWorld();
        w.AddVessel(w.AddCompany());

        Assert.Equal(0, await AisPositionWriter.ApplyAsync(w.Db, [new AisPosition("999999999", 30, 30, null, null, Now)], Ct));
    }

    [Fact]
    public async Task Mmsi_MustBeNineDigits_AndUnique()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        var a = w.AddVessel(company, name: "A");
        var b = w.AddVessel(company, name: "B");

        await Assert.ThrowsAsync<CharterException>(() => w.Vessels.UpdateAsync(company, a.Id, new SaveVesselRequest { Mmsi = "12345" }, Ct));
        await w.Vessels.UpdateAsync(company, a.Id, new SaveVesselRequest { Mmsi = "622123456" }, Ct);
        await Assert.ThrowsAsync<CharterException>(() => w.Vessels.UpdateAsync(company, b.Id, new SaveVesselRequest { Mmsi = "622123456" }, Ct));
    }

    [Fact]
    public async Task Dto_ShowsThePosition_AndChangingTheMmsiClearsIt()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        var vessel = w.AddVessel(company);
        await w.Vessels.UpdateAsync(company, vessel.Id, new SaveVesselRequest { Mmsi = "622123456" }, Ct);
        await AisPositionWriter.ApplyAsync(w.Db, [new AisPosition("622123456", 31.20, 29.88, 0.1, null, Now)], Ct);

        var dto = await w.Vessels.UpdateAsync(company, vessel.Id, new SaveVesselRequest(), Ct);
        Assert.Equal("622123456", dto.Mmsi);
        Assert.NotNull(dto.Position);
        Assert.Equal(31.20, dto.Position.Latitude);
        Assert.Contains("Alexandria", dto.Position.NearestPort);

        dto = await w.Vessels.UpdateAsync(company, vessel.Id, new SaveVesselRequest { Mmsi = "622654321" }, Ct);
        Assert.Null(dto.Position);
        Assert.Null(vessel.Latitude);

        dto = await w.Vessels.UpdateAsync(company, vessel.Id, new SaveVesselRequest { Mmsi = "" }, Ct);
        Assert.Null(dto.Mmsi);
    }
}
