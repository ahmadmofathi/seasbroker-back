using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Seasbroker.Infrastructure.Persistence.Entities;
using Seasbroker.Modules.Charter.Application;

namespace Seasbroker.Modules.Charter.Tests;

/// <summary>The client's chartering review: status flow, approval order, specs, booked periods, chat.</summary>
public class CharterReviewTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public async Task QuotationSent_OnlyAfterTheOwnerReplies_AndFallsBackWhenTheyDecline()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        w.AddVessel(company);
        var client = Guid.NewGuid();
        var request = await w.Requests.CreateAsync(client, w.NewRequest(), Ct);

        var q = await w.Quotations.RequestAsync(client, request.Id, request.Matches![0].Id, Ct);
        Assert.Equal(CharterRequestStatus.QuotationRequested, w.Db.CharterRequests.Single().Status);

        await w.Quotations.DeclineAsync(company, q.Id, "busy", Ct);
        Assert.Equal(CharterRequestStatus.Matched, w.Db.CharterRequests.Single().Status);
    }

    [Fact]
    public async Task VesselCantBeApproved_BeforeItsCompany()
    {
        using var w = new TestWorld();
        var company = w.AddCompany(approval: ApprovalState.Pending);
        var vessel = w.AddVessel(company, approval: ApprovalState.Pending);
        var admin = new CharterAdminService(w.Db, w.Settings, w.Vessels, w.Notifier);

        await Assert.ThrowsAsync<CharterException>(() => admin.SetVesselApprovalAsync(vessel.Id, true, Ct));

        company.ApprovalStatus = ApprovalState.Approved;
        w.Db.SaveChanges();
        var approved = await admin.SetVesselApprovalAsync(vessel.Id, true, Ct);
        Assert.Equal(ApprovalState.Approved, approved.ApprovalStatus);
    }

    [Fact]
    public async Task BookedVessel_ShowsItsBookedPeriod_AndIsNotAvailableToday()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        var vessel = w.AddVessel(company);
        var today = DateTime.UtcNow.Date;
        w.Db.CharterBookings.Add(new CharterBooking
        {
            ReferenceNumber = "BK-T", VesselId = vessel.Id, CompanyId = company.Id, ClientUserId = Guid.NewGuid(),
            CharterRequestId = Guid.NewGuid(), QuotationId = Guid.NewGuid(),
            StartDate = today.AddDays(-1), EndDate = today.AddDays(9), Status = CharterBookingStatus.Confirmed,
        });
        w.Db.SaveChanges();

        var dto = (await w.Vessels.MapAsync([vessel], null, null, Ct))[0];

        Assert.Single(dto.BookedPeriods);
        Assert.Equal("Busy", dto.AvailabilityStatus);
    }

    [Fact]
    public async Task Specs_AreValidated_StoredAndFilterable()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        var tug = w.AddVessel(company, "Strong Tug", CharterVesselTypes.Tugboat);
        var weak = w.AddVessel(company, "Weak Tug", CharterVesselTypes.Tugboat);

        await w.Vessels.UpdateAsync(company, tug.Id, new SaveVesselRequest
        { Specs = new() { ["bollardPull"] = J("80"), ["fifi"] = J("true"), ["nonsense"] = J("1") } }, Ct);
        await w.Vessels.UpdateAsync(company, weak.Id, new SaveVesselRequest { Specs = new() { ["bollardPull"] = J("30") } }, Ct);

        // Wrong kind is rejected.
        await Assert.ThrowsAsync<CharterException>(() => w.Vessels.UpdateAsync(
            company, tug.Id, new SaveVesselRequest { Specs = new() { ["fifi"] = J("\"maybe\"") } }, Ct));

        Assert.DoesNotContain("nonsense", w.Db.Vessels.Single(v => v.Id == tug.Id).SpecsJson!);

        // Owner edits wait for approval before they are public again.
        Assert.Empty((await w.Vessels.SearchPublicAsync(new VesselSearch(null, null, null, null, null, null, null, 1, 20), Ct)).Items);
        foreach (var v in w.Db.Vessels) v.ApprovalStatus = ApprovalState.Approved;
        w.Db.SaveChanges();

        var found = await w.Vessels.SearchPublicAsync(new VesselSearch(null, null, null, null, null, null, null, 1, 20, null,
            new Dictionary<string, string> { ["bollardPull"] = "50" }), Ct);
        Assert.Equal("Strong Tug", found.Items.Single().Name);

        var byName = await w.Vessels.SearchPublicAsync(new VesselSearch(null, null, null, null, null, null, null, 1, 20, "Weak"), Ct);
        Assert.Equal("Weak Tug", byName.Items.Single().Name);
    }

    [Fact]
    public async Task Chat_IsOnlyForTheClientAndTheOwner()
    {
        using var w = new TestWorld();
        var company = w.AddCompany();
        w.AddVessel(company);
        var client = Guid.NewGuid();
        var request = await w.Requests.CreateAsync(client, w.NewRequest(), Ct);
        var q = await w.Quotations.RequestAsync(client, request.Id, request.Matches![0].Id, Ct);
        var chat = new CharterChatService(w.Db, w.Notifier);

        await chat.SendAsync(client, q.Id, "Can you do 850/day?", Ct);
        await chat.SendAsync(company.OwnerUserId, q.Id, "Yes.", Ct);

        var asClient = await chat.ListAsync(client, q.Id, Ct);
        Assert.Equal(2, asClient.Count);
        Assert.True(asClient[0].Mine);
        Assert.False(asClient[1].Mine);
        Assert.Equal(2, w.Notifier.Events.Count(e => e == "chat"));

        await Assert.ThrowsAsync<CharterException>(() => chat.ListAsync(Guid.NewGuid(), q.Id, Ct));
        await Assert.ThrowsAsync<CharterException>(() => chat.SendAsync(Guid.NewGuid(), q.Id, "hi", Ct));
        await Assert.ThrowsAsync<CharterException>(() => chat.SendAsync(client, q.Id, "   ", Ct));
    }

    [Fact]
    public async Task ExpiringDocument_IsRemindedOnce()
    {
        using var w = new TestWorld();
        var vessel = w.AddVessel(w.AddCompany());
        w.Db.VesselDocuments.Add(new VesselDocument
        { VesselId = vessel.Id, DocType = "Class Certificate", FileName = "c.pdf", StorageKey = "k", ExpiresOn = DateTime.UtcNow.Date.AddDays(20) });
        w.Db.VesselDocuments.Add(new VesselDocument
        { VesselId = vessel.Id, DocType = "P&I Insurance", FileName = "p.pdf", StorageKey = "k2", ExpiresOn = DateTime.UtcNow.Date.AddDays(200) });
        w.Db.SaveChanges();

        var provider = new ServiceCollection()
            .AddSingleton(w.Db)
            .AddSingleton<ICharterNotifier>(w.Notifier)
            .BuildServiceProvider();
        var reminder = new VesselDocumentReminder(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<VesselDocumentReminder>.Instance);

        await reminder.RunOnceAsync(Ct);
        await reminder.RunOnceAsync(Ct);

        Assert.Single(w.Notifier.Events, e => e == "document-expiring");
    }
}
