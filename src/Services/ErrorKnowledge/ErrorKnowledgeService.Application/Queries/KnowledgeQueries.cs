using ErrorKnowledgeService.Application.Common;
using SharedKernel;
namespace ErrorKnowledgeService.Application.Queries;
public sealed class KnowledgeQueries(IKnowledgeReadStore store, ITicketAccess ticketAccess) : IKnowledgeQueries
{
    public async Task<KnowledgeDto?> Get(Guid id, CancellationToken ct)
    {
        var result = await store.Get(id, ct);
        if (result is not null) await ticketAccess.EnsureByKnowledgeAsync(id, false, ct);
        return result;
    }
    public async Task<IReadOnlyList<KnowledgeDto>> List(string codeTicket, CancellationToken ct)
    {
        await ticketAccess.EnsureByCodeAsync(codeTicket, false, ct);
        return await store.List(codeTicket, ct);
    }
}
