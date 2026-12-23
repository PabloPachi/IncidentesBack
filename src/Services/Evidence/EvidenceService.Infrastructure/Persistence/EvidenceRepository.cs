using System.Data;
using Dapper;
using EvidenceService.Domain.Entities;
using EvidenceService.Domain.Repositories;
using Persistence;
using SharedKernel;

namespace EvidenceService.Infrastructure.Persistence;

public sealed class EvidenceRepository(ISqlConnectionFactory factory, ICurrentUser user) : IEvidenceRepository
{
    private const string Select = """
        SELECT e.ImageEvidenceId,e.TicketId,e.CreatedByUserId,e.ErrorKnowledgeId,e.GridFsFileId,
        e.FileName,e.MimeType,a.Code AS AssociationType,e.UploadedAt,e.UploadRequestHash,e.DeletedAt,e.DeletedByUserId
        FROM dbo.ImageEvidences e JOIN dbo.EvidenceAssociationTypes a ON a.AssociationTypeId=e.AssociationTypeId
        """;

    public async Task<long?> GetTicketIdAsync(Guid? knowledgeId, string? codeTicket, CancellationToken cancellationToken = default)
    {
        using var connection = factory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<long?>(new CommandDefinition("""
            SELECT t.TicketId FROM dbo.Tickets t JOIN dbo.ErrorKnowledge k ON k.TicketId=t.TicketId
            WHERE t.DeletedAt IS NULL AND k.ErrorKnowledgeId=@knowledgeId
            AND (@codeTicket IS NULL OR t.CodeTicket=@codeTicket)
            """, new { knowledgeId, codeTicket = string.IsNullOrWhiteSpace(codeTicket) ? null : codeTicket.Trim().ToUpperInvariant() },
            cancellationToken: cancellationToken));
    }

    public async Task<Evidence?> GetByIdAsync(Guid evidenceId, CancellationToken cancellationToken = default)
    {
        using var connection = factory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<Evidence>(new CommandDefinition(Select + """
             JOIN dbo.Tickets t ON t.TicketId=e.TicketId
             WHERE e.ImageEvidenceId=@evidenceId AND e.DeletedAt IS NULL AND t.DeletedAt IS NULL
            """, new { evidenceId }, cancellationToken: cancellationToken));
    }

    public async Task<Evidence?> GetUploadAsync(Guid evidenceId, CancellationToken cancellationToken = default)
    {
        using var connection = factory.CreateConnection();
        return await FindUpload(connection, null, evidenceId, cancellationToken);
    }

    private static Task<Evidence?> FindUpload(IDbConnection c, IDbTransaction? tx, Guid evidenceId, CancellationToken ct)
        => c.QuerySingleOrDefaultAsync<Evidence>(new CommandDefinition(Select + " WHERE e.ImageEvidenceId=@evidenceId",
            new { evidenceId }, tx, cancellationToken: ct));

    public async Task<Evidence> AddAsync(Evidence evidence, CancellationToken cancellationToken = default)
    {
        using var c = factory.CreateConnection();
        c.Open();
        using var tx = c.BeginTransaction();
        var permission = await TicketWriteGuard.Load(c, tx, evidence.TicketId, cancellationToken);
        permission.EnsureEvidenceWrite(user, evidence.AssociationType);
        var previous = await FindUpload(c, tx, evidence.ImageEvidenceId, cancellationToken);
        if (previous is not null)
        {
            if (previous.CreatedByUserId != user.Id || previous.UploadRequestHash != evidence.UploadRequestHash || !previous.IsActive)
                throw new InvalidOperationException("UploadId ya se utilizó para otra carga o la evidencia fue eliminada.");
            tx.Commit();
            return previous;
        }
        var affected = await c.ExecuteAsync(new CommandDefinition("""
            INSERT dbo.ImageEvidences(ImageEvidenceId,TicketId,CreatedByUserId,ErrorKnowledgeId,
                GridFsFileId,FileName,MimeType,AssociationTypeId,UploadedAt,UploadRequestHash)
            SELECT @ImageEvidenceId,k.TicketId,@CreatedByUserId,k.ErrorKnowledgeId,
                @GridFsFileId,@FileName,@MimeType,a.AssociationTypeId,@UploadedAt,@UploadRequestHash
            FROM dbo.ErrorKnowledge k CROSS JOIN dbo.EvidenceAssociationTypes a
            WHERE k.TicketId=@TicketId AND k.ErrorKnowledgeId=@ErrorKnowledgeId AND a.Code=@AssociationType
            AND ((a.Code='ERROR' AND LEN(LTRIM(RTRIM(k.TechnicalError)))>0)
                OR (a.Code='CAUSE' AND LEN(LTRIM(RTRIM(k.RootCause)))>0)
                OR (a.Code='RESOLUTION' AND LEN(LTRIM(RTRIM(k.ResolutionApplied)))>0))
            """, evidence, tx, cancellationToken: cancellationToken));
        if (affected == 0) throw new InvalidOperationException("Guarde primero el texto de la etapa correspondiente en el conocimiento del ticket.");
        tx.Commit();
        return evidence;
    }

    public async Task UpdateAsync(Evidence evidence, CancellationToken cancellationToken = default)
    {
        using var c = factory.CreateConnection();
        c.Open();
        using var tx = c.BeginTransaction();
        var permission = await TicketWriteGuard.Load(c, tx, evidence.TicketId, cancellationToken);
        permission.EnsureEvidenceWrite(user, evidence.AssociationType);
        var affected = await c.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.ImageEvidences SET FileName=@FileName
            WHERE ImageEvidenceId=@ImageEvidenceId AND TicketId=@TicketId AND DeletedAt IS NULL
            """, evidence, tx, cancellationToken: cancellationToken));
        if (affected == 0) throw new InvalidOperationException("La evidencia cambió o ya fue eliminada.");
        tx.Commit();
    }

    public async Task DeleteAsync(Evidence evidence, CancellationToken cancellationToken = default)
    {
        using var c = factory.CreateConnection();
        c.Open();
        using var tx = c.BeginTransaction();
        var permission = await TicketWriteGuard.Load(c, tx, evidence.TicketId, cancellationToken);
        permission.EnsureEvidenceWrite(user, evidence.AssociationType);
        var affected = await c.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.ImageEvidences SET DeletedAt=@DeletedAt,DeletedByUserId=@DeletedByUserId
            WHERE ImageEvidenceId=@ImageEvidenceId AND TicketId=@TicketId AND DeletedAt IS NULL
            """, evidence, tx, cancellationToken: cancellationToken));
        if (affected == 0) throw new InvalidOperationException("La evidencia cambió o ya fue eliminada.");
        tx.Commit();
    }
}
