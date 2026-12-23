namespace TicketWorkflowService.Application.Common;

public sealed record TicketAuditEntryDto(
    string EventCode, string StageCode, int? ActorUserId, string ActorName,
    int? TargetUserId, string? TargetName, DateTime OccurredAt,
    string? Comment, bool IsHistoricalApproximation);
