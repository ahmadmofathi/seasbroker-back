using Seasbroker.Modules.Charter.Application;
using Seasbroker.Modules.Charter.Application.Ais;

namespace Seasbroker.Modules.Charter.Tests;

/// <summary>Saving vessel positions by MMSI, and locating the nearest port.</summary>
public class AisTrackingTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly DateTime Now = new(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc);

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

        var updated = await AisPositionWriter.ApplyAsync(w.Db, [new AisPosition("622123456", 31.20, 29.88, 8.4, 271.5, Now)], Ct);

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

        await Assert.ThrowsAsync<CharterException>(() => w.Vessels.UpdateAsync(company, vessel.Id, new SaveVesselRequest { Mmsi = "" }, Ct));
        Assert.Equal("622654321", vessel.Mmsi);
    }
}
