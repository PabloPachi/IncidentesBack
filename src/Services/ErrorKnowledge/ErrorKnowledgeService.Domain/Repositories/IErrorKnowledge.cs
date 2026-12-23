using ErrorKnowledgeService.Domain.Entities;

namespace ErrorKnowledgeService.Domain.Repositories;

public interface IKnowledgeRepository
{
    Task<ErrorKnowledge?> GetByIdAsync(Guid errorKnowledgeId, CancellationToken cancellationToken);
    Task AddAsync( ErrorKnowledge errorKnowledge,CancellationToken cancellationToken);
    Task UpdateAsync(ErrorKnowledge errorKnowledge,CancellationToken cancellationToken);
    Task DeleteAsync(Guid errorKnowledgeId,CancellationToken cancellatioNToken);
}
