using SharedKernel;
using TicketWorkflowService.Application.Common;

namespace TicketWorkflowService.Application.Queries;

public sealed class TicketQueries(ITicketReadStore store, ITicketAuditReadStore audit, ICurrentUser user) : ITicketQueries
{
    public async Task<TicketDto?> Get(string code, CancellationToken ct)
    {
        user.RequireRole(Roles.Requester, Roles.Developer, Roles.Admin);
        var ticket = await store.Get(code, ct);
        if (ticket is not null && user.Role == Roles.Requester) user.RequireOwner(ticket.CreatedByUserId);
        return ticket;
    }

    public async Task<IReadOnlyList<TicketAuditEntryDto>> GetAudit(string code, CancellationToken ct)
    {
        user.RequireRole(Roles.Requester, Roles.Developer, Roles.Admin);
        var ticket = await store.Get(code, ct) ?? throw new KeyNotFoundException("El ticket no existe.");
        if (user.Role == Roles.Requester) user.RequireOwner(ticket.CreatedByUserId);
        return await audit.Get(code, ct);
    }

    public Task<IReadOnlyList<TicketDto>> List(CancellationToken ct)
    {
        user.RequireRole(Roles.Requester, Roles.Developer, Roles.Admin);
        return store.List(user.Role == Roles.Requester ? user.Id : null, ct);
    }

    public Task<IReadOnlyList<TicketDto>> ListByUser(int userId, CancellationToken ct)
    {
        user.RequireOwner(userId);
        return store.List(userId, ct);
    }
}
