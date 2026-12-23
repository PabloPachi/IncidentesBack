using TicketWorkflowService.Application.Common;

namespace TicketWorkflowService.Application.Queries;

public interface ITicketReadStore
{
    Task<TicketDto?> Get(string code, CancellationToken ct);
    Task<IReadOnlyList<TicketDto>> List(int? createdByUserId, CancellationToken ct);
}
