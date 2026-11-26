using System.ComponentModel.DataAnnotations;

namespace ClaimFlow.Api.Claims;

public sealed record SubmitClaim(
    ClaimType Type, DateOnly IncidentDate,
    [Required, MaxLength(2000)] string Description,
    [Range(typeof(long), "1", "1000000000000")] long ClaimedAmount);

public sealed record ClaimAmount([Range(typeof(long), "0", "1000000000000")] long? Amount);
public sealed record ClaimText([Required, MaxLength(2000)] string Text);
public sealed record ClaimSummary(Guid Id, string Reference, ClaimType Type, ClaimStatus Status,
    string Market, string Currency, long ClaimedAmount, string? OfficerId, DateTime UpdatedAt, DateOnly IncidentDate);
public enum AssignmentFilter { Mine, Unassigned }
public sealed record ClaimDetails(ClaimSummary Summary, DateOnly IncidentDate, string Description,
    long? EstimatedAmount, long? ApprovedAmount, long SettledAmount, string? DecisionReason,
    IReadOnlyList<InformationDetails> InformationRequests);
public sealed record InformationDetails(Guid Id, string Prompt, DateTime RequestedAt,
    string? Response, DateTime? RespondedAt);
public sealed record HistoryEntry(ClaimStatus? PreviousStatus, ClaimStatus NewStatus, string Action,
    DateTime Timestamp);

internal sealed record ClaimActor(string Id, string Market, bool IsOfficer);
internal sealed record ClaimChange(ClaimDetails? Details, int StatusCode, string? Error = null);
