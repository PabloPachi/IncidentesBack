
using EvidenceService.Domain.Entities;

namespace EvidenceService.Domain.Repositories;

public interface IEvidenceRepository
{
    Task<long?> GetTicketIdAsync(Guid? knowledgeId, string? codeTicket, CancellationToken cancellationToken = default);
    Task<Evidence?> GetByIdAsync(Guid evidenceId, CancellationToken cancellationToken = default);
    Task<Evidence?> GetUploadAsync(Guid evidenceId, CancellationToken cancellationToken = default);
    Task<Evidence> AddAsync(Evidence evidence, CancellationToken cancellationToken = default);
    Task UpdateAsync(Evidence evidence, CancellationToken cancellationToken = default);   

    Task DeleteAsync(Evidence evidence, CancellationToken cancellationToken = default);

}
