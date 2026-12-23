using System.ComponentModel.DataAnnotations;

namespace TicketWorkflowService.Application.Commands.DtoCommands;

public sealed record UpdateTicketDto
{
    [StringLength(300, MinimumLength = 1)]
    public string? Title { get; init; }


}
