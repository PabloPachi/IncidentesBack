using TicketWorkflowService.Application.Common;

namespace TicketWorkflowService.Application.Queries;

public interface ITicketQueries
{
    Task<TicketDto?> Get(string code, CancellationToken ct);
    Task<IReadOnlyList<TicketAuditEntryDto>> GetAudit(string code, CancellationToken ct);
    Task<IReadOnlyList<TicketDto>> List(CancellationToken ct);
    Task<IReadOnlyList<TicketDto>> ListByUser(int userId, CancellationToken ct);
}
