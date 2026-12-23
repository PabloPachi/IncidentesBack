using Dapper;
using ErrorKnowledgeService.Domain.Entities;
using ErrorKnowledgeService.Domain.Repositories;
using Persistence;
using SharedKernel;
namespace ErrorKnowledgeService.Infrastructure.Persistence.Repositories;

public sealed class KnowledgeRepository(ISqlConnectionFactory factory, ICurrentUser user) : IKnowledgeRepository
{
    private const string Select = """
        SELECT k.ErrorKnowledgeId,k.TicketId,t.CodeTicket AS Codeticket,k.RootCause,k.TechnicalError,k.ResolutionApplied,
        k.LoggedByUserId,k.LoggedAt,k.LastModifiedByUserId,k.LastModifiedAt
        FROM dbo.ErrorKnowledge k JOIN dbo.Tickets t ON t.TicketId=k.TicketId
        """;
    public async Task<ErrorKnowledge?> GetByIdAsync(Guid errorKnowledgeId, CancellationToken cancellationToken)
    {
        using var c = factory.CreateConnection();
        return await c.QuerySingleOrDefaultAsync<ErrorKnowledge>(new CommandDefinition(Select+" WHERE k.ErrorKnowledgeId=@errorKnowledgeId AND t.DeletedAt IS NULL",
            new { errorKnowledgeId }, cancellationToken: cancellationToken));
    }
    public async Task AddAsync(ErrorKnowledge knowledge, CancellationToken cancellationToken)
    {
        using var c = factory.CreateConnection();
        var affected = await c.ExecuteAsync(new CommandDefinition("""
            INSERT dbo.ErrorKnowledge(ErrorKnowledgeId,TicketId,TechnicalError,RootCause,ResolutionApplied,LoggedByUserId,LoggedAt)
            SELECT @ErrorKnowledgeId,TicketId,@TechnicalError,@RootCause,@ResolutionApplied,@LoggedByUserId,@LoggedAt
            FROM dbo.Tickets WHERE CodeTicket=@Codeticket AND DeletedAt IS NULL AND CurrentStatusId=2
            """, knowledge, cancellationToken: cancellationToken));
        if (affected == 0) throw new InvalidOperationException("El incidente ya no está EN_PROCESO.");
        await AddHistory(c, knowledge.ErrorKnowledgeId, "ERROR", knowledge.LoggedByUserId, knowledge.LoggedAt, cancellationToken);
        if (!string.IsNullOrWhiteSpace(knowledge.RootCause)) await AddHistory(c, knowledge.ErrorKnowledgeId, "CAUSE", knowledge.LoggedByUserId, knowledge.LoggedAt, cancellationToken);
        if (!string.IsNullOrWhiteSpace(knowledge.ResolutionApplied)) await AddHistory(c, knowledge.ErrorKnowledgeId, "RESOLUTION", knowledge.LoggedByUserId, knowledge.LoggedAt, cancellationToken);
    }
    public async Task UpdateAsync(ErrorKnowledge knowledge, CancellationToken cancellationToken)
    {
        using var c = factory.CreateConnection();
        c.Open();
        using var tx = c.BeginTransaction();
        var permission = await TicketWriteGuard.Load(c, tx, knowledge.TicketId, cancellationToken);
        permission.EnsureTechnicalErrorWrite(user);
        var before = await c.QuerySingleAsync<DocumentationValues>(new CommandDefinition(
            "SELECT TechnicalError,RootCause,ResolutionApplied FROM dbo.ErrorKnowledge WHERE ErrorKnowledgeId=@id",
            new { id = knowledge.ErrorKnowledgeId }, tx, cancellationToken: cancellationToken));
        if (permission.CurrentStatus == "SOLICITUD")
        {
            var current = await c.QuerySingleAsync<ErrorKnowledge>(new CommandDefinition(
                Select + " WHERE k.ErrorKnowledgeId=@ErrorKnowledgeId", knowledge, tx, cancellationToken: cancellationToken));
            if (knowledge.RootCause != current.RootCause || knowledge.ResolutionApplied != current.ResolutionApplied)
                throw new ForbiddenException("La causa y la solución requieren un desarrollador asignado en EN_PROCESO.");
        }
        var affected = await c.ExecuteAsync(new CommandDefinition("""
            UPDATE k SET RootCause=@RootCause,TechnicalError=@TechnicalError,ResolutionApplied=@ResolutionApplied,
            LastModifiedByUserId=@LastModifiedByUserId,LastModifiedAt=CASE WHEN k.LastModifiedAt>=CAST(@LastModifiedAt AS datetime2(3)) THEN DATEADD(millisecond,1,k.LastModifiedAt) ELSE CAST(@LastModifiedAt AS datetime2(3)) END
            FROM dbo.ErrorKnowledge k JOIN dbo.Tickets t ON t.TicketId=k.TicketId
            WHERE k.ErrorKnowledgeId=@ErrorKnowledgeId AND t.DeletedAt IS NULL AND t.CurrentStatusId IN (1,2)
            AND (k.LastModifiedAt=@ExpectedLastModifiedAt OR (k.LastModifiedAt IS NULL AND @ExpectedLastModifiedAt IS NULL))
            """, Parameters(knowledge), tx, cancellationToken: cancellationToken));
        if (affected == 0) throw new InvalidOperationException("El incidente ya no está EN_PROCESO.");
        if (before.TechnicalError != knowledge.TechnicalError) await AddHistory(c, tx, knowledge, "ERROR", cancellationToken);
        if (before.RootCause != knowledge.RootCause) await AddHistory(c, tx, knowledge, "CAUSE", cancellationToken);
        if (before.ResolutionApplied != knowledge.ResolutionApplied) await AddHistory(c, tx, knowledge, "RESOLUTION", cancellationToken);
        tx.Commit();
    }

    private static DynamicParameters Parameters(ErrorKnowledge knowledge)
    {
        var parameters = new DynamicParameters(knowledge);
        parameters.Add("ExpectedLastModifiedAt", knowledge.ExpectedLastModifiedAt, System.Data.DbType.DateTime2);
        parameters.Add("LastModifiedAt", knowledge.LastModifiedAt, System.Data.DbType.DateTime2);
        return parameters;
    }
    private static Task<int> AddHistory(System.Data.IDbConnection c, Guid id, string stage, int actor, DateTime at, CancellationToken ct)
        => c.ExecuteAsync(new CommandDefinition("INSERT dbo.TicketDocumentationHistory(ErrorKnowledgeId,StageCode,ChangedByUserId,ChangedAt) VALUES(@id,@stage,@actor,@at)", new { id, stage, actor, at }, cancellationToken: ct));
    private static Task<int> AddHistory(System.Data.IDbConnection c, System.Data.IDbTransaction tx, ErrorKnowledge knowledge, string stage, CancellationToken ct)
        => c.ExecuteAsync(new CommandDefinition("INSERT dbo.TicketDocumentationHistory(ErrorKnowledgeId,StageCode,ChangedByUserId,ChangedAt) VALUES(@id,@stage,@actor,@at)", new { id = knowledge.ErrorKnowledgeId, stage, actor = knowledge.LastModifiedByUserId, at = knowledge.LastModifiedAt }, tx, cancellationToken: ct));
    private sealed class DocumentationValues { public string TechnicalError { get; set; } = ""; public string? RootCause { get; set; } public string? ResolutionApplied { get; set; } }
    public async Task DeleteAsync(Guid errorKnowledgeId, CancellationToken cancellationToken)
    {
        using var c = factory.CreateConnection();
        var affected = await c.ExecuteAsync(new CommandDefinition("""
            DELETE k FROM dbo.ErrorKnowledge k JOIN dbo.Tickets t ON t.TicketId=k.TicketId
            WHERE k.ErrorKnowledgeId=@errorKnowledgeId AND t.DeletedAt IS NULL AND t.CurrentStatusId=2
            AND NOT EXISTS(SELECT 1 FROM dbo.ImageEvidences WHERE ErrorKnowledgeId=@errorKnowledgeId)
            """, new { errorKnowledgeId }, cancellationToken: cancellationToken));
        if (affected == 0) throw new InvalidOperationException("No se puede eliminar: tiene evidencias o el incidente ya no está EN_PROCESO.");
    }
}
