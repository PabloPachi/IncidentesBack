using ErrorKnowledgeService.Domain.Exceptions;
namespace ErrorKnowledgeService.Domain.Entities;
public sealed class ErrorKnowledge
{
    public Guid ErrorKnowledgeId { get; private set; }
    public long TicketId { get; private set; }
    public string Codeticket { get; private set; } = "";
    public string? RootCause { get; private set; }
    public string TechnicalError { get; private set; } = "";
    public string? ResolutionApplied { get; private set; }
    public int LoggedByUserId { get; private set; }
    public DateTime LoggedAt { get; private set; }
    public int? LastModifiedByUserId { get; private set; }
    public DateTime? LastModifiedAt { get; private set; }
    public DateTime? ExpectedLastModifiedAt { get; private set; }
    private ErrorKnowledge() { }
    public static ErrorKnowledge Create(string codeTicket, string? rootCause, string? technicalError, string? resolutionApplied, int userId)
    {
        if (userId <= 0) throw new DomainException("El usuario es requerido.");
        var code = codeTicket.Trim().ToUpperInvariant();
        if (code.Length is 0 or > 30) throw new DomainException("CodeTicket admite hasta 30 caracteres.");
        var value = new ErrorKnowledge { ErrorKnowledgeId = Guid.NewGuid(), Codeticket = code, LoggedAt = DateTime.UtcNow, LoggedByUserId = userId };
        value.SetDocumentation(rootCause, technicalError, resolutionApplied); return value;
    }
    public ErrorKnowledge Update(string? codeTicket, string? rootCause, string? technicalError, string? resolutionApplied, int modifiedBy)
    {
        if (modifiedBy <= 0) throw new DomainException("El usuario es requerido.");
        if (codeTicket is not null && !codeTicket.Trim().Equals(Codeticket, StringComparison.OrdinalIgnoreCase))
            throw new DomainException("No se puede trasladar la documentación a otro incidente.");
        ExpectedLastModifiedAt = LastModifiedAt;
        SetDocumentation(rootCause, technicalError, resolutionApplied);
        LastModifiedByUserId = modifiedBy; LastModifiedAt = DateTime.UtcNow;
        return this;
    }
    private void SetDocumentation(string? cause, string? error, string? resolution)
    {
        var technical = (error ?? TechnicalError).Trim();
        if (technical.Length == 0) throw new DomainException("El error técnico es requerido.");
        TechnicalError = technical; RootCause = (cause ?? RootCause)?.Trim(); ResolutionApplied = (resolution ?? ResolutionApplied)?.Trim();
        if (!string.IsNullOrWhiteSpace(ResolutionApplied) && string.IsNullOrWhiteSpace(RootCause))
            throw new DomainException("Debe identificar la causa raíz antes de registrar la solución.");
    }
}
