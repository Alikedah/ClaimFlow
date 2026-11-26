namespace ClaimFlow.Api.Claims;

public enum ClaimType { Motor = 1, Property }
public enum ClaimStatus { Submitted, UnderReview, Assessment, AwaitingInformation, Approved, Rejected, Settled }
public enum ClaimAction { Assign, Assess, RequestInformation, Respond, Approve, Reject, Settle }

public sealed class ClaimRecord
{
    public Guid Id { get; init; }
    public required string Reference { get; init; }
    public required string ClaimantId { get; init; }
    public string? OfficerId { get; set; }
    public ClaimType Type { get; init; }
    public required string Market { get; init; }
    public required string Currency { get; init; }
    public DateOnly IncidentDate { get; init; }
    public required string Description { get; init; }
    public long ClaimedAmount { get; init; }
    public long? EstimatedAmount { get; set; }
    public long? ApprovedAmount { get; set; }
    public long SettledAmount { get; set; }
    public ClaimStatus Status { get; set; }
    public string? DecisionReason { get; set; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; set; }
    public Guid Version { get; set; }
    public List<InformationRequest> InformationRequests { get; } = [];
}

public sealed class InformationRequest
{
    public Guid Id { get; init; }
    public Guid ClaimId { get; init; }
    public required string Prompt { get; init; }
    public required string RequestedBy { get; init; }
    public DateTime RequestedAt { get; init; }
    public string? Response { get; set; }
    public DateTime? RespondedAt { get; set; }
}

public sealed class ClaimHistory
{
    public long Id { get; init; }
    public Guid ClaimId { get; init; }
    public ClaimStatus? PreviousStatus { get; init; }
    public ClaimStatus NewStatus { get; init; }
    public required string Action { get; init; }
    public required string ActorId { get; init; }
    public DateTime Timestamp { get; init; }
}

public sealed class OutboxMessage
{
    public Guid Id { get; init; }
    public Guid ClaimId { get; init; }
    public required string EventType { get; init; }
    public required string Payload { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? PublishedAt { get; set; }
    public DateTime? NextAttemptAt { get; set; }
    public int Attempts { get; set; }
}
