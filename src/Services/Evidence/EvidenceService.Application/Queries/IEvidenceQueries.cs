
using EvidenceService.Application.Common;

namespace EvidenceService.Application.Queries;

public interface IEvidenceQueries
{
    Task<EvidenceDto?> Get(Guid id, CancellationToken ct);
    Task<IReadOnlyList<EvidenceDto>> List(Guid knowledgeId, CancellationToken ct);
    Task<IReadOnlyList<EvidenceDto>> ListByTicket(string codeTicket, CancellationToken ct);
    Task<EvidenceDownload> Download(Guid id, CancellationToken ct); 
}
