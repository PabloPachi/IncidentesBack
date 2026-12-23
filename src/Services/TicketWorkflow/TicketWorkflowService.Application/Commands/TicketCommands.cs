using SharedKernel;
using TicketWorkflowService.Application.Notifications;
using TicketWorkflowService.Application.Commands.DtoCommands;
using TicketWorkflowService.Application.Common;
using TicketWorkflowService.Domain.Entities;
using TicketWorkflowService.Domain.Repositories;

namespace TicketWorkflowService.Application.Commands;

public sealed class TicketCommands(ITicketRepository repository, ICurrentUser user, ITicketNotifier notifier) : ITicketCommand
{
    public async Task<TicketDto> Create(CreateTicketDto request, CancellationToken ct)
    {
        user.RequireRole(Roles.Requester, Roles.Admin);
        var ticket = Ticket.Create(user.Id, request.Title, request.TechnicalError);
        await repository.AddAsync(ticket, ct);
        var result = TicketDto.From(ticket);
        await notifier.Notify(TicketNotification.From(result, TicketNotificationKind.Created, user.Id));
        return result;
    }

    public async Task<TicketDto> Update(string code, UpdateTicketDto request, CancellationToken ct)
    {
        user.RequireRole(Roles.Requester, Roles.Admin);
        var ticket = await Load(code, ct);
        user.RequireOwner(ticket.CreatedByUserId);
        ticket.Update(request.Title);
        return await Save(ticket, ct);
    }

    public async Task Delete(string code, CancellationToken ct)
    {
        user.RequireRole(Roles.Requester, Roles.Admin);
        var ticket = await Load(code, ct);
        user.RequireOwner(ticket.CreatedByUserId);
        ticket.Delete(user.Id);
        await repository.UpdateAsync(ticket, ct);
        await notifier.Notify(TicketNotification.From(TicketDto.From(ticket), TicketNotificationKind.Deleted, user.Id));
    }

    public async Task<TicketDto> Approve(string code, CancellationToken ct)
    {
        user.RequireRole(Roles.Admin);
        var ticket = await Load(code, ct);
        ticket.Approve(user.Id);
        return await Save(ticket, ct, TicketNotificationKind.Approved);
    }

    public async Task<TicketDto> Reject(string code, string reason, CancellationToken ct)
    {
        user.RequireRole(Roles.Admin);
        var ticket = await Load(code, ct);
        ticket.Reject(user.Id, reason);
        return await Save(ticket, ct, TicketNotificationKind.Rejected);
    }

    public async Task<TicketDto> Assign(string code, int developerId, CancellationToken ct)
    {
        user.RequireRole(Roles.Admin, Roles.Developer);
        if (user.Role == Roles.Developer && developerId != user.Id) throw new ForbiddenException();
        var ticket = await Load(code, ct);
        if (user.Role == Roles.Developer && ticket.AssignedDeveloperId is not null && ticket.AssignedDeveloperId != user.Id)
            throw new ForbiddenException();
        var previous = ticket.AssignedDeveloperId;
        ticket.Assign(developerId, user.Id);
        if (previous == developerId) return TicketDto.From(ticket);
        return await Save(ticket, ct, previous.HasValue ? TicketNotificationKind.Reassigned : TicketNotificationKind.Assigned);
    }

    public async Task<TicketDto> Resolve(string code, CancellationToken ct)
    {
        user.RequireRole(Roles.Developer, Roles.Admin);
        var ticket = await Load(code, ct);
        if (user.Role != Roles.Admin && ticket.AssignedDeveloperId != user.Id) throw new ForbiddenException();
        ticket.Resolve(user.Id, await repository.HasSolutionAsync(ticket.TicketId, ct));
        return await Save(ticket, ct, TicketNotificationKind.Resolved);
    }

    public async Task<TicketDto> AcceptSolution(string code, CancellationToken ct)
    {
        user.RequireRole(Roles.Requester, Roles.Admin);
        var ticket = await Load(code, ct);
        user.RequireOwner(ticket.CreatedByUserId);
        var developer = ticket.AssignedDeveloperId;
        ticket.AcceptSolution(user.Id);
        return await Save(ticket, ct, TicketNotificationKind.Closed, developer);
    }

    private async Task<Ticket> Load(string code, CancellationToken ct)
        => await repository.GetByCodeAsync(code, ct) ?? throw new KeyNotFoundException("El ticket no existe.");

    private async Task<TicketDto> Save(Ticket ticket, CancellationToken ct, TicketNotificationKind? kind = null, int? developer = null)
    {
        await repository.UpdateAsync(ticket, ct);
        var result = TicketDto.From(ticket);
        if (kind.HasValue) await notifier.Notify(TicketNotification.From(result, kind.Value, user.Id, developer));
        return result;
    }
}
