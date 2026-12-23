using Dapper;
using SharedKernel;

namespace Persistence;

public sealed class SqlTicketAccess(ISqlConnectionFactory factory, ICurrentUser user) : ITicketAccess
{
    private const string Select = """
        SELECT t.CreatedByUserId,a.DeveloperId AS AssignedDeveloperId,s.Code AS CurrentStatus
        FROM dbo.Tickets t JOIN dbo.TicketStatus s ON s.TicketStatusId=t.CurrentStatusId
        LEFT JOIN dbo.TicketAssignments a ON a.TicketId=t.TicketId AND a.UnassignedAt IS NULL
        WHERE t.DeletedAt IS NULL AND
        """;

    public Task EnsureKnowledgeCreateByCodeAsync(string code, CancellationToken ct)
        => EnsureByCodeAsync(code, true, ct);

    public Task EnsureKnowledgeUpdateAsync(Guid knowledgeId, CancellationToken ct)
        => EnsureTechnicalError(knowledgeId, ct);

    private async Task EnsureTechnicalError(Guid knowledgeId, CancellationToken ct)
    {
        var ticket = await Load("EXISTS(SELECT 1 FROM dbo.ErrorKnowledge k WHERE k.TicketId=t.TicketId AND k.ErrorKnowledgeId=@knowledgeId)", new { knowledgeId }, ct);
        ticket.EnsureTechnicalErrorWrite(user);
    }

    public Task EnsureByCodeAsync(string code, bool write, CancellationToken ct)
        => Ensure("t.CodeTicket=@code", new { code = code.Trim().ToUpperInvariant() }, write, ct);

    public Task EnsureByKnowledgeAsync(Guid knowledgeId, bool write, CancellationToken ct)
        => Ensure("EXISTS(SELECT 1 FROM dbo.ErrorKnowledge k WHERE k.TicketId=t.TicketId AND k.ErrorKnowledgeId=@knowledgeId)",
            new { knowledgeId }, write, ct);

    public async Task EnsureEvidenceByTicketAsync(long ticketId, bool write, string associationType, CancellationToken ct)
    {
        var ticket = await Load("t.TicketId=@ticketId", new { ticketId }, ct);
        if (write) ticket.EnsureEvidenceWrite(user, associationType);
        else ticket.EnsureRead(user);
    }

    private async Task Ensure(string filter, object parameters, bool write, CancellationToken ct)
    {
        var ticket = await Load(filter, parameters, ct);
        if (write) ticket.EnsureDocumentationWrite(user);
        else ticket.EnsureRead(user);
    }

    private async Task<TicketPermission> Load(string filter, object parameters, CancellationToken ct)
    {
        user.RequireRole(Roles.Requester, Roles.Developer, Roles.Admin);
        using var c = factory.CreateConnection();
        return await c.QuerySingleOrDefaultAsync<TicketPermission>(new CommandDefinition(
            Select + " " + filter, parameters, cancellationToken: ct))
            ?? throw new KeyNotFoundException("El incidente asociado no existe.");
    }

}
