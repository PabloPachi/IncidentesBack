using System.ComponentModel.DataAnnotations;
namespace EvidenceService.Application.Commands.UpdateEvidence;
public sealed record UpdateEvidenceDto
{
    [StringLength(255, MinimumLength = 1)] public string? FileName { get; init; }
    [RegularExpression("^(ERROR|CAUSE|RESOLUTION|SOLUCION)$")] public string? AssociationType { get; init; }
}
