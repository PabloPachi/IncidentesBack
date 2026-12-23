using System.Data;
using Dapper;
using Persistence;
using TicketWorkflowService.Domain.Entities;
using TicketWorkflowService.Domain.Enums;
using TicketWorkflowService.Domain.Repositories;

namespace TicketWorkflowService.Infrastructure.Persistence.Repositories;

public sealed class TicketRepository(ISqlConnectionFactory factory) : ITicketRepository
{
    private const string Select = """
        SELECT t.TicketId,t.CodeTicket,t.Title,k.TechnicalError,t.CurrentStatusId AS CurrentStatus,
        t.CreatedByUserId,t.CreatedAt,t.DeletedByUserId,t.DeletedAt,
        """ + TicketSql.AuditColumns + " " + TicketSql.From;

    public async Task<Ticket?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        using var c = factory.CreateConnection();
        var row = await c.QuerySingleOrDefaultAsync<TicketRow>(new CommandDefinition(
            Select + " WHERE t.CodeTicket=@code AND t.DeletedAt IS NULL",
            new { code = code.Trim().ToUpperInvariant() }, cancellationToken: cancellationToken));
        return row?.ToDomain();
    }

    public async Task<bool> HasSolutionAsync(long ticketId, CancellationToken cancellationToken)
    {
        using var c = factory.CreateConnection();
        return await c.ExecuteScalarAsync<bool>(new CommandDefinition(SolutionSql,
            new { ticketId }, cancellationToken: cancellationToken));
    }

    private const string SolutionSql = """
        SELECT CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.ErrorKnowledge WITH (UPDLOCK,HOLDLOCK)
        WHERE TicketId=@ticketId AND LEN(LTRIM(RTRIM(TechnicalError)))>0
        AND LEN(LTRIM(RTRIM(RootCause)))>0 AND LEN(LTRIM(RTRIM(ResolutionApplied)))>0)
        THEN 1 ELSE 0 END AS bit)
        """;

    public Task AddAsync(Ticket ticket, CancellationToken cancellationToken = default) => Save(ticket, true, cancellationToken);
    public Task UpdateAsync(Ticket ticket, CancellationToken cancellationToken = default) => Save(ticket, false, cancellationToken);

    private async Task Save(Ticket t, bool create, CancellationToken ct)
    {
        using var c = factory.CreateConnection();
        c.Open();
        using var tx = c.BeginTransaction();
        long id;
        if (create)
        {
            // OUTPUT INTO is required because Tickets has an enabled INSERT trigger.
            // The trigger creates the initial history entry; never insert it a second time.
            id = await c.QuerySingleAsync<long>(new CommandDefinition("""
                DECLARE @Created TABLE (TicketId BIGINT);
                INSERT dbo.Tickets(CodeTicket,Title,CreatedByUserId,CreatedAt,UpdatedAt)
                OUTPUT INSERTED.TicketId INTO @Created
                VALUES(@CodeTicket,@Title,@CreatedByUserId,@CreatedAt,@UpdatedAt);
                SELECT TicketId FROM @Created;
                """, t, tx, cancellationToken: ct));
            // The incident and its initial technical report are one SQL unit of work.
            await c.ExecuteAsync(new CommandDefinition("""
                INSERT dbo.ErrorKnowledge(ErrorKnowledgeId,TicketId,TechnicalError,LoggedByUserId,LoggedAt)
                VALUES(@ErrorKnowledgeId,@id,@TechnicalError,@CreatedByUserId,@CreatedAt)
                """, new { t.ErrorKnowledgeId, id, t.TechnicalError, t.CreatedByUserId, t.CreatedAt }, tx, cancellationToken: ct));
            await c.ExecuteAsync(new CommandDefinition("""
                INSERT dbo.TicketDocumentationHistory(ErrorKnowledgeId,StageCode,ChangedByUserId,ChangedAt)
                VALUES(@ErrorKnowledgeId,'ERROR',@CreatedByUserId,@CreatedAt)
                """, new { t.ErrorKnowledgeId, t.CreatedByUserId, t.CreatedAt }, tx, cancellationToken: ct));
        }
        else
        {
            var p = new DynamicParameters(t);
            p.Add("ExpectedUpdatedAt", t.PersistedUpdatedAt, DbType.DateTime2);
            p.Add("ExpectedStatusId", (byte)t.PersistedStatus);
            p.Add("ExpectedDeveloperId", t.PersistedAssignedDeveloperId);
            id = await c.QuerySingleOrDefaultAsync<long?>(new CommandDefinition("""
                SELECT t.TicketId FROM dbo.Tickets t WITH (UPDLOCK,HOLDLOCK)
                LEFT JOIN dbo.TicketAssignments a ON a.TicketId=t.TicketId AND a.UnassignedAt IS NULL
                WHERE t.TicketId=@TicketId AND t.DeletedAt IS NULL
                AND t.CurrentStatusId=@ExpectedStatusId
                AND (t.UpdatedAt=@ExpectedUpdatedAt OR (t.UpdatedAt IS NULL AND @ExpectedUpdatedAt IS NULL))
                AND (a.DeveloperId=@ExpectedDeveloperId OR (a.DeveloperId IS NULL AND @ExpectedDeveloperId IS NULL))
                """, p, tx, cancellationToken: ct))
                ?? throw new InvalidOperationException("El ticket cambió; vuelva a cargarlo.");

            if (t.AssignmentChanged)
                await c.ExecuteAsync(new CommandDefinition("dbo.usp_TicketAssign",
                    new { TicketId = id, DeveloperId = t.AssignedDeveloperId, AssignedByUserId = t.AssignmentChangedByUserId }, tx,
                    commandType: CommandType.StoredProcedure, cancellationToken: ct));

            foreach (var change in t.Changes)
            {
                if (change.NewStatus == TicketStatus.Resuelto &&
                    !await c.ExecuteScalarAsync<bool>(new CommandDefinition(SolutionSql, new { ticketId = id }, tx, cancellationToken: ct)))
                    throw new InvalidOperationException("Debe completar error técnico, causa y solución antes de resolver.");

                await c.ExecuteAsync(new CommandDefinition("dbo.usp_TicketTransition", new
                {
                    TicketId = id, NewStatusId = (byte)change.NewStatus, change.ChangedByUserId, change.Comment
                }, tx, commandType: CommandType.StoredProcedure, cancellationToken: ct));
            }

            if (t.DeletedAt.HasValue)
                await c.ExecuteAsync(new CommandDefinition("dbo.usp_DeleteTicket",
                    new { TicketId = id, t.DeletedByUserId }, tx,
                    commandType: CommandType.StoredProcedure, cancellationToken: ct));

            await c.ExecuteAsync(new CommandDefinition("""
                UPDATE dbo.Tickets SET Title=@Title,
                UpdatedAt=CASE WHEN UpdatedAt>=@UpdatedAt THEN DATEADD(millisecond,1,UpdatedAt) ELSE @UpdatedAt END
                WHERE TicketId=@TicketId
                """, t, tx, cancellationToken: ct));

        }

        var persisted = await c.QuerySingleAsync<TicketRow>(new CommandDefinition(
            Select + " WHERE t.TicketId=@id", new { id }, tx, cancellationToken: ct));
        tx.Commit();
        t.AcceptPersistence(persisted.ToDomain());
    }

    private sealed class TicketRow
    {
        public long TicketId { get; set; }
        public string CodeTicket { get; set; } = "";
        public string Title { get; set; } = "";
        public string TechnicalError { get; set; } = "";
        public Guid ErrorKnowledgeId { get; set; }
        public TicketStatus CurrentStatus { get; set; }
        public int CreatedByUserId { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? ReviewedByAdminId { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public string? RejectionReason { get; set; }
        public int? AssignedDeveloperId { get; set; }
        public DateTime? AssignedAt { get; set; }
        public int? ClosedByUserId { get; set; }
        public DateTime? ClosedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? DeletedByUserId { get; set; }
        public DateTime? DeletedAt { get; set; }

        public Ticket ToDomain() => Ticket.Rehydrate(TicketId, CodeTicket, Title, TechnicalError, CurrentStatus,
            CreatedByUserId, CreatedAt, ReviewedByAdminId, ReviewedAt, RejectionReason, AssignedDeveloperId,
            AssignedAt, ClosedByUserId, ClosedAt, UpdatedAt, DeletedByUserId, DeletedAt, ErrorKnowledgeId);
    }

}
