using System.Linq.Expressions;
using System.Text.Json;
using ClaimFlow.Api.Auth;
using ClaimFlow.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace ClaimFlow.Api.Claims;

public sealed class ClaimService(ClaimFlowDbContext db)
{
    private static readonly Expression<Func<ClaimRecord, ClaimSummary>> Summary =
        claim => new ClaimSummary(claim.Id, claim.Reference, claim.Type, claim.Status, claim.Market,
            claim.Currency, claim.ClaimedAmount, claim.OfficerId, claim.UpdatedAt, claim.IncidentDate);

    private IQueryable<ClaimRecord> Visible(ClaimActor actor) =>
        actor.IsOfficer
            ? db.Claims.Where(claim => claim.Market == actor.Market)
            : db.Claims.Where(claim => claim.ClaimantId == actor.Id);

    internal async Task<List<ClaimSummary>> ListAsync(ClaimActor actor, ClaimStatus? status, int page,
        int pageSize, AssignmentFilter? assignment, CancellationToken ct)
    {
        var query = Visible(actor).AsNoTracking();
        if (status.HasValue)
        {
            query = query.Where(claim => claim.Status == status.Value);
        }

        if (actor.IsOfficer)
        {
            query = assignment switch
            {
                AssignmentFilter.Mine => query.Where(claim => claim.OfficerId == actor.Id),
                AssignmentFilter.Unassigned => query.Where(claim => claim.OfficerId == null),
                _ => query
            };
        }

        return await query.OrderByDescending(claim => claim.UpdatedAt).ThenBy(claim => claim.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).Select(Summary).ToListAsync(ct);
    }

    internal async Task<ClaimDetails?> GetAsync(ClaimActor actor, Guid id, CancellationToken ct)
    {
        var claim = await Visible(actor).AsNoTracking().Include(x => x.InformationRequests)
            .SingleOrDefaultAsync(x => x.Id == id, ct);
        return claim is null ? null : Details(claim);
    }

    internal async Task<List<HistoryEntry>?> HistoryAsync(ClaimActor actor, Guid id, CancellationToken ct)
    {
        if (!await Visible(actor).AnyAsync(claim => claim.Id == id, ct))
        {
            return null;
        }

        return await db.ClaimHistory.AsNoTracking().Where(x => x.ClaimId == id).OrderBy(x => x.Id)
            .Select(x => new HistoryEntry(x.PreviousStatus, x.NewStatus, x.Action, x.Timestamp)).ToListAsync(ct);
    }

    internal async Task<PersonalDashboard> PersonalDashboardAsync(string claimantId, CancellationToken ct)
    {
        var claims = db.Claims.AsNoTracking().Where(claim => claim.ClaimantId == claimantId);
        var counts = await claims.GroupBy(claim => claim.Status)
            .Select(group => new StatusTotal(group.Key, group.Count())).ToDictionaryAsync(x => x.Status, x => x.Count, ct);
        var total = counts.Values.Sum();
        var completed = counts.GetValueOrDefault(ClaimStatus.Rejected) + counts.GetValueOrDefault(ClaimStatus.Settled);
        var recent = await claims.OrderByDescending(claim => claim.UpdatedAt).ThenBy(claim => claim.Id)
            .Take(5).Select(Summary).ToListAsync(ct);
        return new(total, total - completed, counts.GetValueOrDefault(ClaimStatus.AwaitingInformation),
            counts.GetValueOrDefault(ClaimStatus.Approved), completed, recent);
    }

    internal async Task<DashboardSummary> DashboardAsync(string market, string officerId, CancellationToken ct)
    {
        var claims = db.Claims.AsNoTracking().Where(x => x.Market == market);
        var open = claims.Where(x => x.Status != ClaimStatus.Rejected && x.Status != ClaimStatus.Settled);
        var statuses = await claims.GroupBy(x => x.Status)
            .Select(group => new StatusTotal(group.Key, group.Count())).ToListAsync(ct);
        var unassigned = await open.CountAsync(x => x.OfficerId == null, ct);
        var assignments = await claims.Where(x => x.OfficerId != null).GroupBy(x => x.OfficerId!)
            .Select(group => new
            {
                Id = group.Key,
                Open = group.Count(x => x.Status != ClaimStatus.Rejected && x.Status != ClaimStatus.Settled),
                Settled = group.Count(x => x.Status == ClaimStatus.Settled),
                Rejected = group.Count(x => x.Status == ClaimStatus.Rejected)
            }).ToDictionaryAsync(row => row.Id, ct);
        var officerRole = ClaimRoles.Officer.ToUpperInvariant();
        var team = await (from user in db.Users.AsNoTracking()
                          join membership in db.UserRoles on user.Id equals membership.UserId
                          join role in db.Roles on membership.RoleId equals role.Id
                          where user.Market == market && role.NormalizedName == officerRole
                          orderby user.DisplayName, user.Id
                          select new { user.Id, user.DisplayName }).ToListAsync(ct);
        var workload = team.Select(user =>
        {
            var totals = assignments.GetValueOrDefault(user.Id);
            return new OfficerTotal(user.Id, totals?.Open ?? 0, user.DisplayName, totals?.Settled ?? 0, totals?.Rejected ?? 0);
        }).ToList();
        var liabilities = await open.GroupBy(x => x.Currency)
            .Select(group => new CurrencyLiability(group.Key,
                group.Sum(x => (x.ApprovedAmount ?? x.EstimatedAmount ?? 0L) - x.SettledAmount),
                group.Count(x => x.ApprovedAmount == null && x.EstimatedAmount == null))).ToListAsync(ct);
        return new DashboardSummary(statuses.Where(x => x.Status is not (ClaimStatus.Settled or ClaimStatus.Rejected))
            .Sum(x => x.Count), unassigned, statuses, workload, liabilities,
            assignments.GetValueOrDefault(officerId)?.Open ?? 0);
    }

    internal async Task<ClaimChange> SubmitAsync(ClaimActor actor, SubmitClaim input, CancellationToken ct)
    {
        var currency = SupportedMarkets.CurrencyFor(actor.Market);
        var now = DateTime.UtcNow;
        if (currency is null || !Enum.IsDefined(input.Type) || input.IncidentDate == default
            || input.IncidentDate > DateOnly.FromDateTime(now))
        {
            return new(null, 400, "Use a supported claim type, market and incident date.");
        }

        var id = Guid.NewGuid();
        var claim = new ClaimRecord
        {
            Id = id, Reference = $"CF-{id:N}".ToUpperInvariant(), ClaimantId = actor.Id,
            Type = input.Type, Market = actor.Market, Currency = currency, IncidentDate = input.IncidentDate,
            Description = input.Description.Trim(), ClaimedAmount = input.ClaimedAmount,
            Status = ClaimStatus.Submitted, CreatedAt = now, UpdatedAt = now, Version = Guid.NewGuid()
        };
        db.Claims.Add(claim);
        RecordAction(claim, actor, null, "ClaimSubmitted", now);
        await db.SaveChangesAsync(ct);
        return new(Details(claim), 201);
    }

    internal async Task<ClaimChange> ChangeAsync(ClaimActor actor, Guid id, ClaimAction action,
        long? amount, string? text, CancellationToken ct)
    {
        var claim = await Visible(actor).Include(x => x.InformationRequests).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (claim is null)
        {
            return new(null, 404);
        }

        if (actor.IsOfficer && action != ClaimAction.Assign && claim.OfficerId != actor.Id)
        {
            return new(null, 403);
        }

        var previous = claim.Status;
        var now = DateTime.UtcNow;
        switch (action)
        {
            case ClaimAction.Assign when previous == ClaimStatus.Submitted && claim.OfficerId is null:
                claim.OfficerId = actor.Id;
                claim.Status = ClaimStatus.UnderReview;
                break;
            case ClaimAction.Assess when previous == ClaimStatus.UnderReview:
                if (amount.HasValue)
                {
                    claim.EstimatedAmount = amount;
                }
                claim.Status = ClaimStatus.Assessment;
                break;
            case ClaimAction.RequestInformation when previous is ClaimStatus.UnderReview or ClaimStatus.Assessment:
                db.InformationRequests.Add(new InformationRequest
                {
                    Id = Guid.NewGuid(), ClaimId = id, Prompt = text!.Trim(), RequestedBy = actor.Id, RequestedAt = now
                });
                claim.Status = ClaimStatus.AwaitingInformation;
                break;
            case ClaimAction.Respond when previous == ClaimStatus.AwaitingInformation:
                var request = claim.InformationRequests.Single(x => x.RespondedAt is null);
                request.Response = text!.Trim();
                request.RespondedAt = now;
                claim.Status = ClaimStatus.UnderReview;
                break;
            case ClaimAction.Approve when previous == ClaimStatus.Assessment && amount > 0:
                claim.ApprovedAmount = amount;
                claim.Status = ClaimStatus.Approved;
                break;
            case ClaimAction.Reject when previous == ClaimStatus.Assessment:
                claim.DecisionReason = text!.Trim();
                claim.Status = ClaimStatus.Rejected;
                break;
            case ClaimAction.Settle when previous == ClaimStatus.Approved && amount > 0 && amount == claim.ApprovedAmount:
                claim.SettledAmount = amount.Value;
                claim.Status = ClaimStatus.Settled;
                break;
            case ClaimAction.Approve when previous == ClaimStatus.Assessment:
            case ClaimAction.Settle when previous == ClaimStatus.Approved:
                return new(null, 400, "Approve a positive amount or settle the full approved amount.");
            default:
                return new(null, 409, "The claim's current state does not allow this action.");
        }

        claim.UpdatedAt = now;
        claim.Version = Guid.NewGuid();
        var eventType = action switch
        {
            ClaimAction.Assign => "ClaimAssigned",
            ClaimAction.Assess => "ClaimAssessmentStarted",
            ClaimAction.RequestInformation => "InformationRequested",
            ClaimAction.Respond => "InformationProvided",
            ClaimAction.Approve => "ClaimApproved",
            ClaimAction.Reject => "ClaimRejected",
            ClaimAction.Settle => "ClaimSettled",
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };
        RecordAction(claim, actor, previous, eventType, now);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(null, 409, "The claim was updated by another request. Reload and retry.");
        }

        return new(Details(claim), 200);
    }

    private void RecordAction(ClaimRecord claim, ClaimActor actor, ClaimStatus? previous, string eventType, DateTime now)
    {
        db.ClaimHistory.Add(new ClaimHistory
        {
            ClaimId = claim.Id, PreviousStatus = previous, NewStatus = claim.Status,
            Action = eventType, ActorId = actor.Id, Timestamp = now
        });
        var eventId = Guid.NewGuid();
        db.Outbox.Add(new OutboxMessage
        {
            Id = eventId, ClaimId = claim.Id, EventType = eventType, CreatedAt = now,
            Payload = JsonSerializer.Serialize(new
            {
                eventId, eventType, schemaVersion = 1, claimId = claim.Id, timestamp = now,
                status = claim.Status.ToString()
            })
        });
    }

    private static ClaimDetails Details(ClaimRecord claim) => new(
        new ClaimSummary(claim.Id, claim.Reference, claim.Type, claim.Status, claim.Market, claim.Currency,
            claim.ClaimedAmount, claim.OfficerId, claim.UpdatedAt, claim.IncidentDate),
        claim.IncidentDate, claim.Description, claim.EstimatedAmount, claim.ApprovedAmount, claim.SettledAmount,
        claim.DecisionReason, claim.InformationRequests.OrderBy(x => x.RequestedAt)
            .Select(x => new InformationDetails(x.Id, x.Prompt, x.RequestedAt, x.Response, x.RespondedAt)).ToList());
}
