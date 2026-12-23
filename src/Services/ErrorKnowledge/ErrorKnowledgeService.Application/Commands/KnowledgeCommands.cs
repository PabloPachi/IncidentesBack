using ErrorKnowledgeService.Application.Common;
using ErrorKnowledgeService.Domain.Entities;
using ErrorKnowledgeService.Domain.Repositories;
using SharedKernel;
using TicketWorkflowService.Application.Notifications;

namespace ErrorKnowledgeService.Application.Commands;

public sealed class KnowledgeCommands(IKnowledgeRepository repository, ICurrentUser user, ITicketAccess ticketAccess, ITicketNotifier notifier) : IKnowledgeCommands
{
    public async Task<KnowledgeDto> Create(CreateKnowledgeDto request, CancellationToken ct)
    {
        await ticketAccess.EnsureKnowledgeCreateByCodeAsync(request.CodeTicket, ct);
        var knowledge = ErrorKnowledge.Create(
            request.CodeTicket, request.RootCause,
            request.TechnicalError, request.ResolutionApplied,
            user.Id
            );
        await repository.AddAsync(knowledge, ct);
        return ToDto(knowledge);
    }

    public async Task<KnowledgeDto> Update(Guid id, UpdateKnowledgeDto request, CancellationToken ct)
    {
        var knowledge = await repository.GetByIdAsync(id, ct)
            ?? throw new KeyNotFoundException("El conocimiento no existe.");

        await ticketAccess.EnsureKnowledgeUpdateAsync(knowledge.ErrorKnowledgeId, ct);
        if (user.Role == Roles.Requester && (request.RootCause is not null || request.ResolutionApplied is not null))
            throw new ForbiddenException("El solicitante solo puede modificar el error reportado en SOLICITUD.");
        var hadCause = !string.IsNullOrWhiteSpace(knowledge.RootCause);
        var hadSolution = !string.IsNullOrWhiteSpace(knowledge.ResolutionApplied);
        knowledge.Update(null, request.RootCause, request.TechnicalError, request.ResolutionApplied, user.Id);
        await repository.UpdateAsync(knowledge, ct);
        await notifier.NotifyKnowledge(knowledge.Codeticket, user.Id,
            !hadCause && !string.IsNullOrWhiteSpace(knowledge.RootCause),
            !hadSolution && !string.IsNullOrWhiteSpace(knowledge.ResolutionApplied));

        return ToDto(knowledge);
    }

    public async Task Delete(Guid id, CancellationToken ct)
    {
        var knowledge = await repository.GetByIdAsync(id, ct)
            ?? throw new KeyNotFoundException("El conocimiento no existe.");

        await ticketAccess.EnsureByKnowledgeAsync(knowledge.ErrorKnowledgeId, true, ct);
        throw new InvalidOperationException("El reporte técnico inicial forma parte del incidente y no puede eliminarse por separado.");
    }

    private static KnowledgeDto ToDto(ErrorKnowledge value)
        => new(value.ErrorKnowledgeId, value.Codeticket, value.RootCause, value.TechnicalError, value.ResolutionApplied);
}
