namespace ErrorKnowledgeService.Application.Commands;

public sealed record UpdateKnowledgeDto
{
    public string? RootCause { get; init; }
    public string? TechnicalError { get; init; }
    public string? ResolutionApplied { get; init; }
}
