using EvidenceService.Domain.Entities;
namespace EvidenceService.Application.Common;

public sealed record EvidenceDto(Guid ImageEvidenceId, long TicketId, Guid ErrorKnowledgeId,
    string FileName, string MimeType, string AssociationType)
{
    public static EvidenceDto From(Evidence evidence) => new(evidence.ImageEvidenceId,
        evidence.TicketId, evidence.ErrorKnowledgeId ?? throw new InvalidOperationException("La evidencia requiere un reporte técnico."), evidence.FileName, evidence.MimeType, evidence.AssociationType);
}
