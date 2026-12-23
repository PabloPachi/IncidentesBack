using System.ComponentModel.DataAnnotations;
namespace EvidenceService.API.Models;
public sealed class UploadEvidenceRequest
{
    [Required] public Guid? KnowledgeId { get; init; }
    public Guid? UploadId { get; init; }
    [StringLength(30)] public string? CodeTicket { get; init; }
    [Required, RegularExpression("^(ERROR|CAUSE|RESOLUTION|SOLUCION)$")] public required string AssociationType { get; init; }
    [Required] public required IFormFile File { get; init; }
}
