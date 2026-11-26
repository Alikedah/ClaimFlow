using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using ClaimFlow.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimFlow.Api.Claims;

[ApiController]
[Route("api/v1/claims")]
[Authorize(Roles = ClaimRoles.Claimant + "," + ClaimRoles.Officer)]
public sealed class ClaimsController(ClaimService claims) : ControllerBase
{
    private ClaimActor Actor => new(User.FindFirstValue("sub")!, User.FindFirstValue("market")!,
        User.IsInRole(ClaimRoles.Officer));

    [HttpPost]
    [Authorize(Roles = ClaimRoles.Claimant)]
    public async Task<ActionResult<ClaimDetails>> Submit(SubmitClaim input, CancellationToken ct)
    {
        var result = await claims.SubmitAsync(Actor, input, ct);
        return result.Details is { } details
            ? CreatedAtAction(nameof(Get), new { id = details.Summary.Id }, details)
            : Problem(statusCode: result.StatusCode, detail: result.Error);
    }

    [HttpGet]
    public Task<List<ClaimSummary>> List(CancellationToken ct, ClaimStatus? status = null,
        [Range(1, 100000)] int page = 1, [Range(1, 100)] int pageSize = 25,
        AssignmentFilter? assignment = null) =>
        claims.ListAsync(Actor, status, page, pageSize, assignment, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ClaimDetails>> Get(Guid id, CancellationToken ct) =>
        await claims.GetAsync(Actor, id, ct) is { } details ? Ok(details) : NotFound();

    [HttpGet("{id:guid}/history")]
    public async Task<ActionResult<List<HistoryEntry>>> History(Guid id, CancellationToken ct) =>
        await claims.HistoryAsync(Actor, id, ct) is { } entries ? Ok(entries) : NotFound();

    [HttpPost("{id:guid}/assign")]
    [Authorize(Roles = ClaimRoles.Officer)]
    public Task<ActionResult<ClaimDetails>> Assign(Guid id, CancellationToken ct) =>
        Change(id, ClaimAction.Assign, ct);

    [HttpPost("{id:guid}/assess")]
    [Authorize(Roles = ClaimRoles.Officer)]
    public Task<ActionResult<ClaimDetails>> Assess(Guid id, ClaimAmount input, CancellationToken ct) =>
        Change(id, ClaimAction.Assess, ct, amount: input.Amount);

    [HttpPost("{id:guid}/request-information")]
    [Authorize(Roles = ClaimRoles.Officer)]
    public Task<ActionResult<ClaimDetails>> RequestInformation(Guid id, ClaimText input, CancellationToken ct) =>
        Change(id, ClaimAction.RequestInformation, ct, text: input.Text);

    [HttpPost("{id:guid}/information-response")]
    [Authorize(Roles = ClaimRoles.Claimant)]
    public Task<ActionResult<ClaimDetails>> Respond(Guid id, ClaimText input, CancellationToken ct) =>
        Change(id, ClaimAction.Respond, ct, text: input.Text);

    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = ClaimRoles.Officer)]
    public Task<ActionResult<ClaimDetails>> Approve(Guid id, ClaimAmount input, CancellationToken ct) =>
        Change(id, ClaimAction.Approve, ct, amount: input.Amount);

    [HttpPost("{id:guid}/reject")]
    [Authorize(Roles = ClaimRoles.Officer)]
    public Task<ActionResult<ClaimDetails>> Reject(Guid id, ClaimText input, CancellationToken ct) =>
        Change(id, ClaimAction.Reject, ct, text: input.Text);

    [HttpPost("{id:guid}/settle")]
    [Authorize(Roles = ClaimRoles.Officer)]
    public Task<ActionResult<ClaimDetails>> Settle(Guid id, ClaimAmount input, CancellationToken ct) =>
        Change(id, ClaimAction.Settle, ct, amount: input.Amount);

    private async Task<ActionResult<ClaimDetails>> Change(Guid id, ClaimAction action, CancellationToken ct,
        long? amount = null, string? text = null)
    {
        var result = await claims.ChangeAsync(Actor, id, action, amount, text, ct);
        return result.Details is { } details ? Ok(details) : Problem(statusCode: result.StatusCode, detail: result.Error);
    }
}
