using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimFlow.Api.Claims;
using ClaimFlow.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimFlow.Tests;

public sealed class ClaimWorkflowTests(AuthenticationApiFixture api) : IClassFixture<AuthenticationApiFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task OwnersAndMarketScopeProtectReadsAndActions()
    {
        using var owner = await api.SignInAsync("claimant@example.test");
        using var other = await api.SignInAsync("claimant-other@example.test");
        using var singapore = await api.SignInAsync("officer-sg@example.test");
        using var officer = await api.SignInAsync("officer@example.test");
        using var otherOfficer = await api.SignInAsync("officer-other@example.test");
        var claim = await Submit(owner, ClaimType.Property);
        var path = $"api/v1/claims/{claim.Summary.Id}";
        Assert.DoesNotContain(await other.GetFromJsonAsync<List<ClaimSummary>>("api/v1/claims", Json) ?? [],
            item => item.Id == claim.Summary.Id);
        Assert.DoesNotContain(await singapore.GetFromJsonAsync<List<ClaimSummary>>("api/v1/claims", Json) ?? [],
            item => item.Id == claim.Summary.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path + "/history")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await singapore.PostAsync(path + "/assign", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsync(path + "/assign", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await officer.PostAsJsonAsync("api/v1/claims", Input(), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await officer.PostAsync(path + "/assign", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await otherOfficer.PostAsJsonAsync(path + "/assess", new ClaimAmount(50))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await otherOfficer.PostAsync(path + "/assign", null)).StatusCode);
    }

    [Fact]
    public async Task WorkflowRecordsHistoryAndOutboxWithoutBroker()
    {
        using var owner = await api.SignInAsync("claimant@example.test");
        using var officer = await api.SignInAsync("officer@example.test");
        var claim = await Submit(owner, ClaimType.Motor);
        var path = $"api/v1/claims/{claim.Summary.Id}";
        Assert.Equal(HttpStatusCode.OK, (await officer.PostAsync(path + "/assign", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await officer.PostAsJsonAsync(path + "/approve", new ClaimAmount(80))).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await officer.PostAsJsonAsync(path + "/request-information", new ClaimText("Synthetic question"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await owner.PostAsJsonAsync(path + "/information-response", new ClaimText("Synthetic response"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await officer.PostAsJsonAsync(path + "/assess", new ClaimAmount(90))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await officer.PostAsJsonAsync(path + "/reject", new ClaimText(" "))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await officer.PostAsJsonAsync(path + "/approve", new ClaimAmount(80))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await officer.PostAsJsonAsync(path + "/settle", new ClaimAmount(50))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await officer.PostAsJsonAsync(path + "/settle", new ClaimAmount(80))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await officer.PostAsJsonAsync(path + "/settle", new ClaimAmount(80))).StatusCode);
        var history = await owner.GetFromJsonAsync<List<HistoryEntry>>(path + "/history", Json);
        Assert.Equal(7, Assert.IsType<List<HistoryEntry>>(history).Count);
        Assert.Equal(ClaimStatus.Settled, history![^1].NewStatus);
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimFlowDbContext>();
        var events = await db.Outbox.Where(x => x.ClaimId == claim.Summary.Id).ToListAsync();
        Assert.Equal(history.Count, events.Count);
        Assert.All(events, item =>
        {
            Assert.DoesNotContain("Synthetic", item.Payload);
            Assert.Null(item.PublishedAt);
        });
    }

    [Fact]
    public async Task ConcurrentAssignmentHasOneWinnerAndOnlyOneAssignmentEvent()
    {
        using var owner = await api.SignInAsync("claimant@example.test");
        using var officer = await api.SignInAsync("officer@example.test");
        using var otherOfficer = await api.SignInAsync("officer-other@example.test");
        var claim = await Submit(owner, ClaimType.Motor);
        var path = $"api/v1/claims/{claim.Summary.Id}/assign";
        var responses = await Task.WhenAll(officer.PostAsync(path, null), otherOfficer.PostAsync(path, null));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimFlowDbContext>();
        Assert.Equal(1, await db.Outbox.CountAsync(x => x.ClaimId == claim.Summary.Id && x.EventType == "ClaimAssigned"));
        Assert.Equal(1, await db.ClaimHistory.CountAsync(x => x.ClaimId == claim.Summary.Id && x.Action == "ClaimAssigned"));
    }

    [Fact]
    public async Task AnOutboxWriteFailureRollsBackTheClaimAndHistory()
    {
        using var owner = await api.SignInAsync("claimant@example.test");
        using var officer = await api.SignInAsync("officer@example.test");
        var claim = await Submit(owner, ClaimType.Motor);
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimFlowDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER block_assignment_event BEFORE INSERT ON Outbox
            WHEN NEW.EventType = 'ClaimAssigned'
            BEGIN SELECT RAISE(ABORT, 'Synthetic outbox failure'); END;
            """);
        try
        {
            using var response = await officer.PostAsync($"api/v1/claims/{claim.Summary.Id}/assign", null);
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.DoesNotContain("Synthetic outbox failure", await response.Content.ReadAsStringAsync());
            var persisted = await db.Claims.AsNoTracking().SingleAsync(x => x.Id == claim.Summary.Id);
            Assert.Equal(ClaimStatus.Submitted, persisted.Status);
            Assert.Null(persisted.OfficerId);
            Assert.Equal(1, await db.ClaimHistory.CountAsync(x => x.ClaimId == claim.Summary.Id));
            Assert.Equal(1, await db.Outbox.CountAsync(x => x.ClaimId == claim.Summary.Id));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER block_assignment_event");
        }
    }

    [Fact]
    public async Task RejectionIsTerminalAndClearsOutstandingLiability()
    {
        using var owner = await api.SignInAsync("claimant@example.test");
        using var officer = await api.SignInAsync("officer@example.test");
        var claim = await Submit(owner, ClaimType.Property);
        var path = $"api/v1/claims/{claim.Summary.Id}";
        Assert.Equal(HttpStatusCode.OK, (await officer.PostAsync(path + "/assign", null)).StatusCode);
        var before = await officer.GetFromJsonAsync<DashboardSummary>("api/v1/dashboard/summary", Json);
        Assert.Equal(HttpStatusCode.OK, (await officer.PostAsJsonAsync(path + "/assess", new ClaimAmount(90))).StatusCode);
        using var reject = await officer.PostAsJsonAsync(path + "/reject", new ClaimText("Synthetic reason"));
        Assert.Equal(HttpStatusCode.OK, reject.StatusCode);
        Assert.Equal("Synthetic reason", (await reject.Content.ReadFromJsonAsync<ClaimDetails>(Json))!.DecisionReason);
        Assert.Equal(HttpStatusCode.Conflict, (await officer.PostAsJsonAsync(path + "/approve", new ClaimAmount(80))).StatusCode);
        var after = await officer.GetFromJsonAsync<DashboardSummary>("api/v1/dashboard/summary", Json);
        Assert.Equal(before!.OpenClaims - 1, after!.OpenClaims);
        Assert.Equal(before.Liabilities.Sum(x => x.OutstandingMinorUnits), after.Liabilities.Sum(x => x.OutstandingMinorUnits));
    }

    [Fact]
    public async Task InvalidSubmissionAndMarketScopedLiability()
    {
        using var owner = await api.SignInAsync("claimant@example.test");
        using var singaporeOwner = await api.SignInAsync("claimant-sg@example.test");
        using var officer = await api.SignInAsync("officer@example.test");
        using var singaporeOfficer = await api.SignInAsync("officer-sg@example.test");
        Assert.Equal(HttpStatusCode.BadRequest,
            (await owner.PostAsJsonAsync("api/v1/claims", Input() with { ClaimedAmount = -1 }, Json)).StatusCode);
        var claim = await Submit(owner, ClaimType.Motor);
        var path = $"api/v1/claims/{claim.Summary.Id}";
        Assert.Equal(HttpStatusCode.OK, (await officer.PostAsync(path + "/assign", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await officer.PostAsJsonAsync(path + "/assess", new ClaimAmount(90))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await officer.PostAsJsonAsync(path + "/approve", new ClaimAmount(80))).StatusCode);
        await Submit(singaporeOwner, ClaimType.Property);
        var malaysia = await officer.GetFromJsonAsync<DashboardSummary>("api/v1/dashboard/summary", Json);
        var singapore = await singaporeOfficer.GetFromJsonAsync<DashboardSummary>("api/v1/dashboard/summary", Json);
        Assert.Equal(80, Assert.Single(malaysia!.Liabilities, entry => entry.Currency == "MYR").OutstandingMinorUnits);
        Assert.Contains(malaysia.Statuses, total => total.Status == ClaimStatus.Approved && total.Count > 0);
        Assert.Contains(malaysia.Workload, total => total.OpenClaims > 0);
        Assert.DoesNotContain(malaysia.Liabilities, entry => entry.Currency == "SGD");
        Assert.Equal(1, Assert.Single(singapore!.Liabilities, entry => entry.Currency == "SGD").UnknownEstimates);
        Assert.Equal(1, singapore.UnassignedClaims);
        Assert.Equal(1, singapore.OpenClaims);
        Assert.DoesNotContain(singapore.Liabilities, entry => entry.Currency == "MYR");
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("api/v1/dashboard/summary")).StatusCode);
    }

    [Fact]
    public async Task ClaimListAppliesStatusFilterAndPageLimit()
    {
        using var owner = await api.SignInAsync("claimant@example.test");
        var first = await Submit(owner, ClaimType.Motor);
        var second = await Submit(owner, ClaimType.Property);
        var a = Assert.Single((await owner.GetFromJsonAsync<List<ClaimSummary>>(
            "api/v1/claims?status=Submitted&page=1&pageSize=1", Json))!);
        var b = Assert.Single((await owner.GetFromJsonAsync<List<ClaimSummary>>(
            "api/v1/claims?status=Submitted&page=2&pageSize=1", Json))!);
        Assert.Contains(a.Id, new[] { first.Summary.Id, second.Summary.Id });
        Assert.Contains(b.Id, new[] { first.Summary.Id, second.Summary.Id });
        Assert.NotEqual(a.Id, b.Id);
        Assert.Empty((await owner.GetFromJsonAsync<List<ClaimSummary>>("api/v1/claims?status=Assessment", Json))!);
    }

    private static SubmitClaim Input(ClaimType type = ClaimType.Motor) =>
        new(type, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)), "Synthetic incident", 100);

    private static async Task<ClaimDetails> Submit(HttpClient client, ClaimType type)
    {
        using var response = await client.PostAsJsonAsync("api/v1/claims", Input(type), Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return Assert.IsType<ClaimDetails>(await response.Content.ReadFromJsonAsync<ClaimDetails>(Json));
    }
}
