using TicketWorkflowService.Application.Common;

namespace TicketWorkflowService.Application.Queries;

public interface ITicketAuditReadStore
{
    Task<IReadOnlyList<TicketAuditEntryDto>> Get(string code, CancellationToken ct);
}
