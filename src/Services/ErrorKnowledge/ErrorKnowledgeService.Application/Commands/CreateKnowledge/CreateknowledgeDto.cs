using System.ComponentModel.DataAnnotations;


namespace ErrorKnowledgeService.Application.Commands;
public sealed record CreateKnowledgeDto
{
    [Required]
    [StringLength(30, MinimumLength = 1)]
    public required string CodeTicket { get; init; }

    public string? RootCause {get;init;}

   [Required]
    public required string TechnicalError {get;init;}
   public string? ResolutionApplied {get;init;}

}
