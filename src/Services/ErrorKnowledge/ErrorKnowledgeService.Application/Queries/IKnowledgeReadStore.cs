using ErrorKnowledgeService.Application.Common;
namespace ErrorKnowledgeService.Application.Queries;
public interface IKnowledgeReadStore
{
    Task<KnowledgeDto?> Get(Guid id, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeDto>> List(string codeTicket, CancellationToken ct);
}
