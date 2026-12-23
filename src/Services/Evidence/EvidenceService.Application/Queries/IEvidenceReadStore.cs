using EvidenceService.Application.Common;
namespace EvidenceService.Application.Queries;
public interface IEvidenceReadStore
{
    Task<EvidenceDto?> Get(Guid evidenceId, CancellationToken ct);
    Task<IReadOnlyList<EvidenceDto>> List(Guid knowledgeId, CancellationToken ct);
    Task<IReadOnlyList<EvidenceDto>> ListByTicket(string codeTicket, CancellationToken ct);
    Task<EvidenceFile?> GetFile(Guid evidenceId, CancellationToken ct);
}

public sealed record EvidenceFile(long TicketId, string GridFsFileId, string FileName, string MimeType);
