using Dapper;
using EvidenceService.Application.Common;
using EvidenceService.Application.Queries;
using Persistence;

namespace EvidenceService.Infrastructure.Persistence;

public sealed class EvidenceReadStore(ISqlConnectionFactory factory) : IEvidenceReadStore
{
    private const string Select = """
        SELECT e.ImageEvidenceId,e.TicketId,e.ErrorKnowledgeId,e.FileName,e.MimeType,a.Code AS AssociationType
        FROM dbo.ImageEvidences e JOIN dbo.EvidenceAssociationTypes a ON a.AssociationTypeId=e.AssociationTypeId
        JOIN dbo.Tickets t ON t.TicketId=e.TicketId
        WHERE e.DeletedAt IS NULL AND t.DeletedAt IS NULL
        """;

    public async Task<EvidenceDto?> Get(Guid evidenceId, CancellationToken ct)
    {
        using var connection = factory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<EvidenceDto>(new CommandDefinition(
            Select + " AND e.ImageEvidenceId=@evidenceId", new { evidenceId }, cancellationToken: ct));
    }

    public Task<IReadOnlyList<EvidenceDto>> List(Guid knowledgeId, CancellationToken ct)
        => ListWhere("e.ErrorKnowledgeId=@knowledgeId", new { knowledgeId }, ct);

    public Task<IReadOnlyList<EvidenceDto>> ListByTicket(string codeTicket, CancellationToken ct)
        => ListWhere("t.CodeTicket=@codeTicket", new { codeTicket = codeTicket.Trim().ToUpperInvariant() }, ct);

    private async Task<IReadOnlyList<EvidenceDto>> ListWhere(string filter, object parameters, CancellationToken ct)
    {
        using var connection = factory.CreateConnection();
        return (await connection.QueryAsync<EvidenceDto>(new CommandDefinition(
            Select + " AND " + filter + " ORDER BY e.UploadedAt,e.ImageEvidenceId", parameters, cancellationToken: ct))).ToList();
    }

    public async Task<EvidenceFile?> GetFile(Guid evidenceId, CancellationToken ct)
    {
        using var connection = factory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<EvidenceFile>(new CommandDefinition("""
            SELECT e.TicketId,e.GridFsFileId,e.FileName,e.MimeType FROM dbo.ImageEvidences e
            JOIN dbo.Tickets t ON t.TicketId=e.TicketId
            WHERE e.DeletedAt IS NULL AND t.DeletedAt IS NULL AND e.ImageEvidenceId=@evidenceId
            """, new { evidenceId }, cancellationToken: ct));
    }
}
