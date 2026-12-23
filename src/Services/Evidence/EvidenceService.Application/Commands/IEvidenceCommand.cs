using EvidenceService.Application.Commands.UpdateEvidence;
using EvidenceService.Application.Common;

namespace EvidenceService.Application.Commands;


public interface IEvidenceCommand
{
    
    Task<EvidenceDto> Create(Guid? knowledgeId, string? codeTicket, string associationType,string fileName,string mimeType,Stream content,CancellationToken ct, Guid? uploadId = null);
    Task<EvidenceDto> Update(Guid id, UpdateEvidenceDto request, CancellationToken ct);

    Task Delete(Guid id, CancellationToken ct);
}
