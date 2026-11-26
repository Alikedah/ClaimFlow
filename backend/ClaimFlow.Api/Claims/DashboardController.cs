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
        claims.DashboardAsync(User.FindFirstValue("market")!, ct);
}

public sealed record StatusTotal(ClaimStatus Status, int Count);
public sealed record OfficerTotal(string OfficerId, int OpenClaims);
public sealed record CurrencyLiability(string Currency, long OutstandingMinorUnits, int UnknownEstimates);
public sealed record DashboardSummary(int OpenClaims, int UnassignedClaims, List<StatusTotal> Statuses,
    List<OfficerTotal> Workload, List<CurrencyLiability> Liabilities);
