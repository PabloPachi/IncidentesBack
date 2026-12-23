namespace ErrorKnowledgeService.Application.Common;

public sealed record KnowledgeDto(
    Guid ErrorKnowledgeId,
    string CodeTicket,
    string? RootCause,
    string TechnicalError,
    string? ResolutionApplied
);