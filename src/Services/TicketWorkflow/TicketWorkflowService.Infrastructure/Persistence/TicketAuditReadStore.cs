using Dapper;
using IdentityService.Application.Common.Interfaces;
using Persistence;
using TicketWorkflowService.Application.Common;
using TicketWorkflowService.Application.Queries;

namespace TicketWorkflowService.Infrastructure.Persistence;

public sealed class TicketAuditReadStore(ISqlConnectionFactory factory, IUserService users) : ITicketAuditReadStore
{
    public async Task<IReadOnlyList<TicketAuditEntryDto>> Get(string code, CancellationToken ct)
    {
        using var connection = factory.CreateConnection();
        var rows = (await connection.QueryAsync<AuditRow>(new CommandDefinition("""
            SELECT EventCode,StageCode,ActorUserId,TargetUserId,OccurredAt,Comment,IsHistoricalApproximation
            FROM (
              SELECT CASE WHEN h.PreviousStatusId IS NULL THEN 'CREATED' WHEN h.NewStatusId=2 THEN 'APPROVED'
                WHEN h.NewStatusId=4 THEN 'REJECTED' WHEN h.NewStatusId=3 THEN 'RESOLVED' WHEN h.NewStatusId=5 THEN 'CLOSED' END EventCode,
                'TICKET' StageCode,h.ChangedByUserId ActorUserId,CAST(NULL AS INT) TargetUserId,h.ChangedAt OccurredAt,h.Comment,CAST(0 AS BIT) IsHistoricalApproximation
              FROM dbo.TicketStatusHistory h JOIN dbo.Tickets t ON t.TicketId=h.TicketId
              WHERE t.CodeTicket=@code AND h.NewStatusId IN (1,2,3,4,5)
              UNION ALL
              SELECT 'ASSIGNED','ASSIGNMENT',a.AssignedByUserId,a.DeveloperId,a.AssignedAt,NULL,CAST(0 AS BIT)
              FROM dbo.TicketAssignments a JOIN dbo.Tickets t ON t.TicketId=a.TicketId WHERE t.CodeTicket=@code
              UNION ALL
              SELECT 'DOCUMENTATION',h.StageCode,h.ChangedByUserId,NULL,h.ChangedAt,NULL,h.IsHistoricalApproximation
              FROM dbo.TicketDocumentationHistory h JOIN dbo.ErrorKnowledge k ON k.ErrorKnowledgeId=h.ErrorKnowledgeId
              JOIN dbo.Tickets t ON t.TicketId=k.TicketId WHERE t.CodeTicket=@code
            ) events ORDER BY OccurredAt
            """, new { code = code.Trim().ToUpperInvariant() }, cancellationToken: ct))).ToList();
        var ids = rows.SelectMany(x => new int?[] { x.ActorUserId, x.TargetUserId }).Where(x => x.HasValue).Select(x => x!.Value).Distinct();
        var names = new Dictionary<int, string>();
        foreach (var id in ids) names[id] = (await users.GetUserByIdAsync(id))?.FullUsername ?? $"Usuario #{id}";
        return rows.Select(x => new TicketAuditEntryDto(x.EventCode, x.StageCode, x.ActorUserId,
            x.ActorUserId is int actor ? names.GetValueOrDefault(actor, $"Usuario #{actor}") : "No registrado",
            x.TargetUserId, x.TargetUserId is int target ? names.GetValueOrDefault(target, $"Usuario #{target}") : null,
            x.OccurredAt, x.Comment, x.IsHistoricalApproximation)).ToList();
    }

    private sealed class AuditRow
    {
        public string EventCode { get; set; } = "";
        public string StageCode { get; set; } = "";
        public int? ActorUserId { get; set; }
        public int? TargetUserId { get; set; }
        public DateTime OccurredAt { get; set; }
        public string? Comment { get; set; }
        public bool IsHistoricalApproximation { get; set; }
    }
}
