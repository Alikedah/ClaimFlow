using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimFlow.Api.Claims;

namespace ClaimFlow.Tests;

public sealed class DashboardTests(AuthenticationApiFixture api) : IClassFixture<AuthenticationApiFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task PersonalDashboardCountsBeyondThePageAndIsolatesClaimants()
    {
        using var owner = await api.SignInAsync("claimant-other@example.test");
        using var other = await api.SignInAsync("claimant-sg@example.test");
        using var officer = await api.SignInAsync("officer@example.test");
        var owned = new List<ClaimDetails>();
        for (var index = 0; index < 26; index++)
        {
            owned.Add(await Submit(owner));
        }
        await Submit(other);
        var id = owned[^1].Summary.Id;
        await Act(officer, id, "assign");
        await Act(officer, id, "request-information", new ClaimText("Synthetic request"));

        var page = await owner.GetFromJsonAsync<List<ClaimSummary>>("api/v1/claims", Json);
        var summary = await owner.GetFromJsonAsync<PersonalDashboard>("api/v1/dashboard/personal", Json);
        Assert.Equal(25, page!.Count);
        Assert.Equal(26, summary!.TotalClaims);
        Assert.Equal(26, summary.ActiveClaims);
        Assert.Equal(1, summary.AwaitingResponse);
        Assert.Equal(5, summary.RecentClaims.Count);
        Assert.All(summary.RecentClaims, row => Assert.Contains(owned, item => item.Summary.Id == row.Id));
        Assert.Equal(1, (await other.GetFromJsonAsync<PersonalDashboard>("api/v1/dashboard/personal", Json))!.TotalClaims);
        using var denied = await officer.GetAsync("api/v1/dashboard/personal");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        await Act(owner, id, "information-response", new ClaimText("Synthetic response"));
        Assert.Equal(0, (await owner.GetFromJsonAsync<PersonalDashboard>("api/v1/dashboard/personal", Json))!.AwaitingResponse);
    }

    [Fact]
    public async Task OfficerReportsNamedMarketTeamIncludingZeroWorkloadAndCompletedClaims()
    {
        using var owner = await api.SignInAsync("claimant@example.test");
        using var officer = await api.SignInAsync("officer@example.test");
        using var singapore = await api.SignInAsync("officer-sg@example.test");
        using var rosterPeer = await api.SignInAsync("officer-other@example.test");
        var approved = (await Submit(owner)).Summary.Id;
        await Act(officer, approved, "assign");
        await Act(officer, approved, "assess", new ClaimAmount(110));
        await Act(officer, approved, "request-information", new ClaimText("Confirm details"));
        await Act(owner, approved, "information-response", new ClaimText("Confirmed"));
        var reassessed = await Act(officer, approved, "assess", new ClaimAmount(null));
        Assert.Equal(110, reassessed.EstimatedAmount);
        await Act(officer, approved, "approve", new ClaimAmount(100));
        var beforeSettlement = await officer.GetFromJsonAsync<DashboardSummary>("api/v1/dashboard/summary", Json);
        Assert.True(beforeSettlement!.MyActiveClaims > 0);
        Assert.Contains(beforeSettlement.Liabilities, row => row.Currency == "MYR" && row.OutstandingMinorUnits >= 100);
        var mine = await officer.GetFromJsonAsync<List<ClaimSummary>>("api/v1/claims?assignment=Mine", Json);
        Assert.Contains(mine!, row => row.Id == approved);
        var notMine = await rosterPeer.GetFromJsonAsync<List<ClaimSummary>>("api/v1/claims?assignment=Mine", Json);
        Assert.DoesNotContain(notMine!, row => row.Id == approved);
        await Act(officer, approved, "settle", new ClaimAmount(100));

        var rejected = (await Submit(owner)).Summary.Id;
        await Act(officer, rejected, "assign");
        await Act(officer, rejected, "assess", new ClaimAmount(null));
        await Act(officer, rejected, "reject", new ClaimText("Synthetic decision"));
        var report = await officer.GetFromJsonAsync<DashboardSummary>("api/v1/dashboard/summary", Json);
        Assert.Equal(report!.TotalClaims - report.OpenClaims, report.CompletedClaims);
        var me = Assert.Single(report.Workload, row => row.DisplayName == "Demo Officer");
        Assert.Equal(1, me.SettledClaims);
        Assert.Equal(1, me.RejectedClaims);
        Assert.Equal(2, me.CompletedClaims);
        Assert.Equal(0, Assert.Single(report.Workload, row => row.DisplayName == "Demo Second Officer").OpenClaims);
        Assert.DoesNotContain(report.Workload, row => row.DisplayName.Contains("Singapore"));
        Assert.All(report.Liabilities, row => Assert.Equal("MYR", row.Currency));
        var singaporeReport = await singapore.GetFromJsonAsync<DashboardSummary>("api/v1/dashboard/summary", Json);
        Assert.Equal("Demo Singapore Officer", Assert.Single(singaporeReport!.Workload).DisplayName);
        Assert.All(singaporeReport.Liabilities, row => Assert.Equal("SGD", row.Currency));
    }

    [Fact]
    public async Task DevelopmentOpenApiOmitsWeatherScaffold()
    {
        using var client = api.CreateHttpsClient();
        using var response = await client.GetAsync("/openapi/v1.json");
        response.EnsureSuccessStatusCode();
        var document = await response.Content.ReadAsStringAsync();
        Assert.Contains("/api/v1/dashboard/personal", document);
        Assert.DoesNotContain("WeatherForecast", document, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<ClaimDetails> Submit(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("api/v1/claims",
            new SubmitClaim(ClaimType.Motor, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)),
                "Synthetic incident", 150), Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ClaimDetails>(Json))!;
    }

    private static async Task<ClaimDetails> Act(HttpClient client, Guid id, string action, object? input = null)
    {
        using var response = await client.PostAsync($"api/v1/claims/{id}/{action}",
            input is null ? null : JsonContent.Create(input));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ClaimDetails>(Json))!;
    }
}
