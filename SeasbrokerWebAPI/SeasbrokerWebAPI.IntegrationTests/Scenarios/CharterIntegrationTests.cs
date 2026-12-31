using System.Net;
using System.Net.Http.Json;
using Seasbroker.Modules.Charter.Application;
using Seasbroker.Modules.Identity.Application.DTOs;
using Seasbroker.Modules.Identity.Application.Services;
using SeasbrokerWebAPI.IntegrationTests.Infrastructure;
using SeasbrokerWebAPI.IntegrationTests.Support;

namespace SeasbrokerWebAPI.IntegrationTests.Scenarios;

/// <summary>End-to-end charter marketplace flow over HTTP against SQL Server (real SQL translation, constraints and transactions).</summary>
[Collection(IntegrationTestCollection.Name)]
public sealed class CharterIntegrationTests
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = IntegrationJson.Options;
    private readonly SqlServerIntegrationFixture _fixture;

    public CharterIntegrationTests(SqlServerIntegrationFixture fixture) => _fixture = fixture;

    private async Task<HttpClient> RegisterAsync(string type, string? companyName = null)
    {
        var email = UniqueTestData.Email(type.ToLowerInvariant());
        var response = await _fixture.Client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            Email = email, Password = "Charter_Test_12!", DisplayName = $"{type} {email}", AccountType = type, CompanyName = companyName ?? "Test Co", Phone = "+201001234567", Country = "EG", ProjectField = "Offshore", JobRole = "Manager",
        }, Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(Json);
        Assert.Contains(type, auth!.User.Roles);
        return _fixture.CreateAuthenticatedClient(auth.AccessToken);
    }

    private async Task<HttpClient> AdminAsync() => _fixture.CreateAuthenticatedClient(await _fixture.Client.LoginSuperuserAsync());

    private static async Task<T> Ok<T>(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {body}");
        return System.Text.Json.JsonSerializer.Deserialize<T>(body, Json)!;
    }

    private static string Url(string path) => path;

    /// <summary>Company registers, admin approves it, company adds a vessel and admin approves the vessel.</summary>
    private async Task<(HttpClient Company, CharterVesselDto Vessel)> LiveVesselAsync(
        HttpClient admin, string area = "Red Sea", decimal daily = 1000, string type = "Supply Boat")
    {
        var company = await RegisterAsync("Company", $"Integration Marine {Guid.NewGuid():N}"[..30]);
        var profile = await Ok<CompanyDto>(await company.GetAsync("/api/charter/company/profile"));
        Assert.Equal("Pending", profile.ApprovalStatus);
        await Ok<CompanyDto>(await admin.PostAsync($"/api/charter/admin/companies/{profile.Id}/approve", null));

        var vessel = await Ok<CharterVesselDto>(await company.PostAsJsonAsync("/api/charter/company/vessels", new SaveVesselRequest
        {
            Name = $"MV {Guid.NewGuid():N}"[..12], VesselType = type, Capacity = 900, OperatingArea = area,
            DailyRate = daily, MobilizationCost = 500, DemobilizationCost = 250, ImoNumber = IntegrationTestDefaults.ImoNumber(), Mmsi = IntegrationTestDefaults.Mmsi(),
        }, Json));
        Assert.Equal("Pending", vessel.ApprovalStatus);

        vessel = await Ok<CharterVesselDto>(await admin.PostAsync($"/api/charter/admin/vessels/{vessel.Id}/approve", null));
        return (company, vessel);
    }

    private static CreateCharterRequestRequest NewRequest(string area = "Red Sea", int days = 10, DateTime? start = null) => new()
    {
        Area = area, VesselType = "Supply Boat", DurationDays = days, RequiredCapacity = 500,
        StartDate = start ?? DateTime.UtcNow.Date.AddDays(60), Submit = true,
    };

    [Fact]
    public async Task FullMarketplaceFlow_RegisterApproveMatchQuoteAcceptConfirm()
    {
        var admin = await AdminAsync();
        var (company, vessel) = await LiveVesselAsync(admin, area: "Gulf of Aden");

        // Public config and browsing need no login.
        var config = await Ok<CharterConfigDto>(await _fixture.Client.GetAsync("/api/charter/config"));
        Assert.Equal("USD", config.Currency);
        Assert.Contains(config.Areas, a => a.Name == "Gulf of Aden");
        var listed = await Ok<PagedResult<CharterVesselDto>>(await _fixture.Client.GetAsync("/api/charter/vessels?area=Gulf%20of%20Aden"));
        Assert.Contains(listed.Items, v => v.Id == vessel.Id);

        // Client submits a request and receives a ranked recommendation with the cost breakdown.
        var client = await RegisterAsync("Client");
        var request = await Ok<CharterRequestDto>(await client.PostAsJsonAsync("/api/charter/requests", NewRequest("Gulf of Aden"), Json));
        Assert.Equal("Matched", request.Status);
        var match = request.Matches!.Single(m => m.Vessel!.Id == vessel.Id);
        Assert.Equal("Best Match", request.Matches![0].Label);
        Assert.Equal(10000m, match.Costs.TotalRentalCost);
        Assert.Equal(10750m, match.Costs.EstimatedTotalCost);

        // Quotation request -> company sees it, answers it.
        var requested = await Ok<CharterQuotationDto>(await client.PostAsJsonAsync(
            $"/api/charter/requests/{request.Id}/quotations", new RequestQuotationRequest { MatchResultId = match.Id }, Json));
        Assert.Equal("Requested", requested.Status);

        var companyView = await Ok<PagedResult<CharterQuotationDto>>(await company.GetAsync("/api/charter/company/quotations"));
        Assert.Contains(companyView.Items, q => q.Id == requested.Id);

        var submitted = await Ok<CharterQuotationDto>(await company.PostAsJsonAsync(
            $"/api/charter/company/quotations/{requested.Id}/submit",
            new SubmitQuotationRequest { DailyRate = 950, MobilizationCost = 400, DemobilizationCost = 200, ValidityDays = 7 }, Json));
        Assert.Equal(9500m + 600m, submitted.Costs.EstimatedTotalCost);

        // Client compares and accepts -> booking, vessel reserved.
        var booking = await Ok<CharterBookingDto>(await client.PostAsync($"/api/charter/quotations/{requested.Id}/accept", null));
        Assert.Equal("PendingConfirmation", booking.Status);
        Assert.Equal(request.StartDate, booking.StartDate);

        var confirmed = await Ok<CharterBookingDto>(await company.PostAsync($"/api/charter/company/bookings/{booking.Id}/confirm", null));
        Assert.Equal("Confirmed", confirmed.Status);

        // The vessel is unavailable for those dates, but not "permanently busy".
        var during = await Ok<CharterVesselDto>(await _fixture.Client.GetAsync(
            $"/api/charter/vessels/{vessel.Id}?startDate={request.StartDate:O}&durationDays=3"));
        var after = await Ok<CharterVesselDto>(await _fixture.Client.GetAsync(
            $"/api/charter/vessels/{vessel.Id}?startDate={request.StartDate.AddDays(30):O}&durationDays=3"));
        Assert.Equal("Busy", during.AvailabilityStatus);
        Assert.Equal("Available", after.AvailabilityStatus);
        Assert.Equal("Available", during.Status);

        // Notifications reached the right people.
        var clientNotes = await Ok<System.Text.Json.JsonElement>(await client.GetAsync("/api/notifications"));
        Assert.Contains("CharterMatchFound", clientNotes.ToString());
        Assert.Contains("CharterBookingConfirmed", clientNotes.ToString());
        var companyNotes = await Ok<System.Text.Json.JsonElement>(await company.GetAsync("/api/notifications"));
        Assert.Contains("CharterQuotationRequested", companyNotes.ToString());
        Assert.Contains("CharterQuotationAccepted", companyNotes.ToString());

        var stats = await Ok<CharterStatsDto>(await admin.GetAsync("/api/charter/admin/stats"));
        Assert.True(stats.TotalVessels >= 1);
        Assert.True(stats.ConfirmedBookings >= 1);
    }

    [Fact]
    public async Task PendingVesselOrCompany_IsNeverRecommended()
    {
        var admin = await AdminAsync();
        var company = await RegisterAsync("Company", $"Pending Co {Guid.NewGuid():N}"[..28]);
        await company.PostAsJsonAsync("/api/charter/company/vessels", new SaveVesselRequest
        {
            Name = "MV Pending", VesselType = "Tugboat", Capacity = 700, OperatingArea = "West Africa",
            DailyRate = 100, ImoNumber = IntegrationTestDefaults.ImoNumber(), Mmsi = IntegrationTestDefaults.Mmsi(),
        }, Json);

        var preview = await Ok<List<CharterMatchDto>>(await _fixture.Client.PostAsJsonAsync("/api/charter/matches/preview",
            new FindMatchesRequest { Area = "West Africa", VesselType = "Tugboat", DurationDays = 5, RequiredCapacity = 100, StartDate = DateTime.UtcNow.AddDays(30) }, Json));

        Assert.Empty(preview);
        Assert.NotNull(admin);
    }

    [Fact]
    public async Task TwoClientsRacingForTheSameVessel_OnlyOneBookingSucceeds()
    {
        var admin = await AdminAsync();
        var (company, vessel) = await LiveVesselAsync(admin, area: "Gulf of Guinea");
        var start = DateTime.UtcNow.Date.AddDays(90);

        async Task<(HttpClient Client, Guid QuotationId)> ReadyToAcceptAsync()
        {
            var client = await RegisterAsync("Client");
            var request = await Ok<CharterRequestDto>(await client.PostAsJsonAsync(
                "/api/charter/requests", NewRequest("Gulf of Guinea", 10, start), Json));
            var q = await Ok<CharterQuotationDto>(await client.PostAsJsonAsync(
                $"/api/charter/requests/{request.Id}/quotations",
                new RequestQuotationRequest { MatchResultId = request.Matches!.Single(m => m.Vessel!.Id == vessel.Id).Id }, Json));
            await Ok<CharterQuotationDto>(await company.PostAsJsonAsync(
                $"/api/charter/company/quotations/{q.Id}/submit", new SubmitQuotationRequest { DailyRate = 900 }, Json));
            return (client, q.Id);
        }

        var a = await ReadyToAcceptAsync();
        var b = await ReadyToAcceptAsync();

        var responses = await Task.WhenAll(
            a.Client.PostAsync($"/api/charter/quotations/{a.QuotationId}/accept", null),
            b.Client.PostAsync($"/api/charter/quotations/{b.QuotationId}/accept", null));

        var codes = responses.Select(r => r.StatusCode).OrderBy(c => (int)c).ToList();
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], codes);

        var bookings = await Ok<PagedResult<CharterBookingDto>>(await company.GetAsync("/api/charter/company/bookings"));
        Assert.Single(bookings.Items, x => x.Vessel!.Id == vessel.Id);
    }

    [Theory]
    [InlineData("Client", "Company")]
    [InlineData("Company", "Client")]
    public async Task OneAccount_CanAddTheOtherSide(string first, string second)
    {
        var register = new RegisterRequest
        {
            Email = UniqueTestData.Email("both"), Password = "Charter_Test_12!", DisplayName = "Both", AccountType = first,
            CompanyName = "Both Co", Phone = "+201001234567", Country = "EG", ProjectField = "Offshore", JobRole = "Manager",
        };
        var auth = await Ok<AuthResponse>(await _fixture.Client.PostAsJsonAsync("/api/auth/register", register, Json));
        var user = _fixture.CreateAuthenticatedClient(auth.AccessToken);

        // The same email can't register twice; the message points to signing in instead.
        var again = await _fixture.Client.PostAsJsonAsync("/api/auth/register", register, Json);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Contains("already has an account", await again.Content.ReadAsStringAsync());

        // Details are required, and no other role can be asked for.
        Assert.Equal(HttpStatusCode.BadRequest, (await user.PostAsJsonAsync("/api/auth/account-types", new AddAccountTypeRequest { AccountType = second }, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await user.PostAsJsonAsync("/api/auth/account-types", new AddAccountTypeRequest { AccountType = "Superuser" }, Json)).StatusCode);

        // Repeating it changes nothing.
        var add = new AddAccountTypeRequest { AccountType = second, CompanyName = "Both Co", ProjectField = "Port works", JobRole = "Owner" };
        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await user.PostAsJsonAsync("/api/auth/account-types", add, Json)).StatusCode);

        var refreshed = await Ok<AuthResponse>(await _fixture.Client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = auth.RefreshToken }, Json));
        Assert.Equal(["Client", "Company"], refreshed.User.Roles.Order());

        user = _fixture.CreateAuthenticatedClient(refreshed.AccessToken);
        var company = await Ok<CompanyDto>(await user.GetAsync("/api/charter/company/profile"));
        Assert.Equal("Pending", company.ApprovalStatus);
        Assert.Equal("Both Co", company.Name);
        var request = await Ok<CharterRequestDto>(await user.PostAsJsonAsync("/api/charter/requests", NewRequest("North Sea"), Json));
        var seen = await Ok<CharterRequestDto>(await (await AdminAsync()).GetAsync($"/api/charter/admin/requests/{request.Id}"));
        Assert.Equal("Both Co", seen.Client!.CompanyName);
    }

    [Fact]
    public async Task AddingAnAccountType_NeedsASignedInNonAdmin()
    {
        var add = new AddAccountTypeRequest { AccountType = "Company", CompanyName = "X" };
        Assert.Equal(HttpStatusCode.Unauthorized, (await _fixture.Client.PostAsJsonAsync("/api/auth/account-types", add, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await (await AdminAsync()).PostAsJsonAsync("/api/auth/account-types", add, Json)).StatusCode);
    }

    [Fact]
    public async Task Authorization_IsEnforcedByTheBackend()
    {
        var admin = await AdminAsync();
        var (company, vessel) = await LiveVesselAsync(admin, area: "North Sea");
        var client = await RegisterAsync("Client");
        var otherClient = await RegisterAsync("Client");
        var otherCompany = await RegisterAsync("Company", $"Other Co {Guid.NewGuid():N}"[..28]);
        var request = await Ok<CharterRequestDto>(await client.PostAsJsonAsync("/api/charter/requests", NewRequest("North Sea"), Json));

        // Anonymous
        Assert.Equal(HttpStatusCode.Unauthorized, (await _fixture.Client.GetAsync("/api/charter/requests")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _fixture.Client.GetAsync("/api/charter/company/vessels")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _fixture.Client.GetAsync("/api/charter/admin/stats")).StatusCode);

        // Wrong role
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/charter/company/vessels")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/charter/admin/stats")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await company.GetAsync("/api/charter/requests")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await company.PostAsync($"/api/charter/admin/vessels/{vessel.Id}/approve", null)).StatusCode);

        // Someone else's records look non-existent
        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.GetAsync($"/api/charter/requests/{request.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.PostAsync($"/api/charter/requests/{request.Id}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherCompany.GetAsync($"/api/charter/company/requests/{request.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherCompany.PatchAsJsonAsync($"/api/charter/company/vessels/{vessel.Id}", new SaveVesselRequest { DailyRate = 1 }, Json)).StatusCode);
        Assert.Empty((await Ok<PagedResult<CharterRequestDto>>(await otherClient.GetAsync("/api/charter/requests"))).Items);

        // Clients and companies never reach the Seasbroker admin data (cargo, fleet, quotes, matching, chats...).
        string[] adminOnly =
        [
            "/api/collections/vessels/records", "/api/collections/cargoListings/records", "/api/collections/requestedQuotes/records",
            "/api/collections/matches/records", "/api/collections/matchingRules/records", "/api/collections/chats/records",
            "/api/charter/admin/companies", "/api/charter/admin/vessels", "/api/charter/admin/requests",
            "/api/charter/admin/quotations", "/api/charter/admin/bookings", "/api/charter/admin/matches",
        ];
        foreach (var path in adminOnly)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await company.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await _fixture.Client.GetAsync(path)).StatusCode);
        }

        // The admin login refuses non-admin accounts.
        var adminLogin = await _fixture.Client.PostAsJsonAsync("/api/collections/_superusers/auth-with-password",
            new PocketBaseLoginRequest { Identity = "no-such-admin@integration.seasbroker.test", Password = "Charter_Test_12!" }, Json);
        Assert.False(adminLogin.IsSuccessStatusCode);

        // Role escalation through registration is not possible
        var bad = await _fixture.Client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            Email = UniqueTestData.Email("sneaky"), Password = "Charter_Test_12!", DisplayName = "x", AccountType = "Superuser",
        }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task InvalidRequests_ReturnClearValidationErrors()
    {
        var client = await RegisterAsync("Client");

        var response = await client.PostAsJsonAsync("/api/charter/requests", new CreateCharterRequestRequest
        {
            Area = "Atlantis", VesselType = "Submarine", DurationDays = 0, RequiredCapacity = -1, StartDate = DateTime.UtcNow.AddDays(-3),
        }, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(Json);
        Assert.Contains("Area", error!.Message);
        Assert.Contains("Duration", error.Message);
        Assert.Contains("capacity", error.Message);
        Assert.Contains("past", error.Message);
    }
}

internal static class HttpClientJsonExtensions
{
    public static Task<HttpResponseMessage> PatchAsJsonAsync<T>(
        this HttpClient client, string url, T body, System.Text.Json.JsonSerializerOptions options) =>
        client.PatchAsync(url, JsonContent.Create(body, options: options));
}
