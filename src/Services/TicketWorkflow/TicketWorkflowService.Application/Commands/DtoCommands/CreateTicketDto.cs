using System.ComponentModel.DataAnnotations;

namespace TicketWorkflowService.Application.Commands.DtoCommands;

/// <summary>Datos necesarios para crear un ticket.</summary>
public sealed record CreateTicketDto
{

    [Required]
    [StringLength(300, MinimumLength = 1)]
    public required string Title { get; init; }

    [Required]
    [MinLength(1)]
    public required string TechnicalError { get; init; }

}
