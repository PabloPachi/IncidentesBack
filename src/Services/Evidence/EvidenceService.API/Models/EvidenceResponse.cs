namespace EvidenceService.API.Models;

// Relative URLs use the current API origin and respect the configured PathBase.
public sealed record EvidenceResponse(Guid ImageEvidenceId, long TicketId, Guid ErrorKnowledgeId,
    string FileName, string MimeType, string AssociationType, string ImageUrl, string DownloadUrl);
