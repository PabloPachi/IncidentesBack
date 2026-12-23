using Dapper;
using Persistence;
using TicketWorkflowService.Application.Common;
using TicketWorkflowService.Application.Queries;

namespace TicketWorkflowService.Infrastructure.Persistence;

public sealed class TicketReadStore(ISqlConnectionFactory factory) : ITicketReadStore
{
    private const string Select = """
        SELECT t.CodeTicket,t.Title,k.TechnicalError,s.Code AS Status,t.CreatedByUserId,t.CreatedAt,
        """ + TicketSql.AuditColumns + " " + TicketSql.From + " WHERE t.DeletedAt IS NULL";

    public async Task<TicketDto?> Get(string code, CancellationToken ct)
    {
        using var connection = factory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<TicketDto>(new CommandDefinition(
            Select + " AND t.CodeTicket=@code", new { code = code.Trim().ToUpperInvariant() }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<TicketDto>> List(int? createdByUserId, CancellationToken ct)
    {
        using var connection = factory.CreateConnection();
        var filter = createdByUserId.HasValue ? " AND t.CreatedByUserId=@createdByUserId" : "";
        return (await connection.QueryAsync<TicketDto>(new CommandDefinition(
            Select + filter + " ORDER BY t.CreatedAt DESC,t.TicketId DESC", new { createdByUserId }, cancellationToken: ct))).ToList();
    }
}
