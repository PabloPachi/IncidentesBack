using TicketWorkflowService.Domain.Entities;
namespace TicketWorkflowService.Domain.Repositories;
public interface ITicketRepository
{
    Task<Ticket?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task AddAsync(Ticket ticket, CancellationToken cancellationToken = default);
    Task UpdateAsync(Ticket ticket, CancellationToken cancellationToken = default);
    Task<bool> HasSolutionAsync(long ticketId, CancellationToken cancellationToken);
}
