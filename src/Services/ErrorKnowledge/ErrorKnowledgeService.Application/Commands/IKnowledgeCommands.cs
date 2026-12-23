using ErrorKnowledgeService.Application.Common;

namespace ErrorKnowledgeService.Application.Commands;


public interface IKnowledgeCommands
{
    
    Task<KnowledgeDto> Create (CreateKnowledgeDto request, CancellationToken ct);

    Task<KnowledgeDto> Update(Guid id, UpdateKnowledgeDto request, CancellationToken ct);

    Task Delete(Guid id, CancellationToken ct);

}