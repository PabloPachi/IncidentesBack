using TicketWorkflowService.Application.Commands.DtoCommands;
using TicketWorkflowService.Application.Common;
using TicketWorkflowService.Domain.Entities;

namespace TicketWorkflowService.Application.Commands;

public interface ITicketCommand
{
    Task<TicketDto> Create(CreateTicketDto request, CancellationToken ct);
    Task<TicketDto> Update( string code, UpdateTicketDto request, CancellationToken ct);

    Task Delete(string code , CancellationToken ct);

    Task<TicketDto> Approve(string code , CancellationToken ct);
    Task<TicketDto> Reject(string code, string reason, CancellationToken ct);

    Task<TicketDto> Assign(string code, int develloperId, CancellationToken ct);

    Task<TicketDto> Resolve(string code, CancellationToken ct);
    Task<TicketDto> AcceptSolution(string code, CancellationToken ct);


}
