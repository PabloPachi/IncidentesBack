using Dapper;
using ErrorKnowledgeService.Application.Common;
using ErrorKnowledgeService.Application.Queries;
using Persistence;
namespace ErrorKnowledgeService.Infrastructure.Persistence.Repositories;

public sealed class KnowledgeReadStore(ISqlConnectionFactory factory) : IKnowledgeReadStore
{
    private const string Select = """
        SELECT k.ErrorKnowledgeId,t.CodeTicket,k.RootCause,k.TechnicalError,k.ResolutionApplied
        FROM dbo.ErrorKnowledge k JOIN dbo.Tickets t ON t.TicketId=k.TicketId WHERE t.DeletedAt IS NULL
        """;
    public async Task<KnowledgeDto?> Get(Guid id, CancellationToken ct)
    {
        using var connection = factory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<KnowledgeDto>(new CommandDefinition(
            Select+" AND k.ErrorKnowledgeId=@id", new { id }, cancellationToken: ct));
    }
    public async Task<IReadOnlyList<KnowledgeDto>> List(string codeTicket, CancellationToken ct)
    {
        using var connection = factory.CreateConnection();
        return (await connection.QueryAsync<KnowledgeDto>(new CommandDefinition(
            Select+" AND t.CodeTicket=@codeTicket", new { codeTicket = codeTicket.Trim().ToUpperInvariant() }, cancellationToken: ct))).ToList();
    }
}
