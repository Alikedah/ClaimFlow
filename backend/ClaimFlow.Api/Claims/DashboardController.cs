using System.Security.Claims;
using ClaimFlow.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimFlow.Api.Claims;

[ApiController]
[Route("api/v1/dashboard")]
[Authorize(Roles = ClaimRoles.Officer)]
public sealed class DashboardController(ClaimService claims) : ControllerBase
{
    [HttpGet("summary")]
    public Task<DashboardSummary> Summary(CancellationToken ct) =>
        claims.DashboardAsync(User.FindFirstValue("market")!, User.FindFirstValue("sub")!, ct);
}

[ApiController]
[Route("api/v1/dashboard/personal")]
[Authorize(Roles = ClaimRoles.Claimant)]
public sealed class PersonalDashboardController(ClaimService claims) : ControllerBase
{
    [HttpGet]
    public Task<PersonalDashboard> Summary(CancellationToken ct) =>
        claims.PersonalDashboardAsync(User.FindFirstValue("sub")!, ct);
}

public sealed record StatusTotal(ClaimStatus Status, int Count);
public sealed record OfficerTotal(string OfficerId, int OpenClaims, string DisplayName, int SettledClaims, int RejectedClaims)
{
    public int CompletedClaims => SettledClaims + RejectedClaims;
}
public sealed record CurrencyLiability(string Currency, long OutstandingMinorUnits, int UnknownEstimates);
public sealed record DashboardSummary(int OpenClaims, int UnassignedClaims, List<StatusTotal> Statuses,
    List<OfficerTotal> Workload, List<CurrencyLiability> Liabilities, int MyActiveClaims)
{
    public int TotalClaims => Statuses.Sum(status => status.Count);
    public int CompletedClaims => TotalClaims - OpenClaims;
}

public sealed record PersonalDashboard(int TotalClaims, int ActiveClaims, int AwaitingResponse,
    int ApprovedAwaitingSettlement, int CompletedClaims, List<ClaimSummary> RecentClaims);
