using System.Data;
using Dapper;
using SharedKernel;

namespace Persistence;

public static class TicketWriteGuard
{
    // Lock the ticket before changing knowledge or evidence. Transitions and assignments
    // acquire this same lock, so authorization cannot become stale halfway through a write.
    public static async Task<TicketPermission> Load(IDbConnection connection, IDbTransaction transaction,
        long ticketId, CancellationToken ct)
        => await connection.QuerySingleOrDefaultAsync<TicketPermission>(new CommandDefinition("""
            SELECT t.CreatedByUserId,a.DeveloperId AS AssignedDeveloperId,s.Code AS CurrentStatus
            FROM dbo.Tickets t WITH (UPDLOCK,HOLDLOCK)
            JOIN dbo.TicketStatus s ON s.TicketStatusId=t.CurrentStatusId
            LEFT JOIN dbo.TicketAssignments a ON a.TicketId=t.TicketId AND a.UnassignedAt IS NULL
            WHERE t.TicketId=@ticketId AND t.DeletedAt IS NULL
            """, new { ticketId }, transaction, cancellationToken: ct))
            ?? throw new KeyNotFoundException("El incidente no existe o fue eliminado.");
}
