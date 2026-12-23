namespace TicketWorkflowService.Infrastructure.Persistence;

// Keep the API projection and aggregate reconstruction on the same normalized sources.
internal static class TicketSql
{
    internal const string From = """
        FROM dbo.Tickets t
        JOIN dbo.ErrorKnowledge k ON k.TicketId=t.TicketId
        JOIN dbo.TicketStatus s ON s.TicketStatusId=t.CurrentStatusId
        LEFT JOIN dbo.TicketAssignments a ON a.TicketId=t.TicketId AND a.UnassignedAt IS NULL
        OUTER APPLY (
            SELECT TOP (1) h.ChangedByUserId,h.ChangedAt,h.Comment,h.NewStatusId
            FROM dbo.TicketStatusHistory h
            WHERE h.TicketId=t.TicketId AND h.PreviousStatusId=1 AND h.NewStatusId IN (2,4)
            ORDER BY h.HistoryId DESC
        ) review
        OUTER APPLY (
            SELECT TOP (1) h.ChangedByUserId,h.ChangedAt
            FROM dbo.TicketStatusHistory h
            WHERE h.TicketId=t.TicketId AND h.NewStatusId=5
            ORDER BY h.HistoryId DESC
        ) closure
        """;

    internal const string AuditColumns = """
        review.ChangedByUserId AS ReviewedByAdminId,review.ChangedAt AS ReviewedAt,
        CASE WHEN review.NewStatusId=4 THEN review.Comment END AS RejectionReason,
        a.DeveloperId AS AssignedDeveloperId,a.AssignedAt,
        closure.ChangedByUserId AS ClosedByUserId,closure.ChangedAt AS ClosedAt,t.UpdatedAt,k.ErrorKnowledgeId
        """;
}
