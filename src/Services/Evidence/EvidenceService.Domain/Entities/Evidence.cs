using EvidenceService.Domain.Exceptions;
namespace EvidenceService.Domain.Entities;

public sealed class Evidence
{
    public Guid ImageEvidenceId { get; private set; }
    public int CreatedByUserId { get; private set; }
    public long TicketId { get; private set; }
    public Guid? ErrorKnowledgeId { get; private set; }
    public string GridFsFileId { get; private set; } = string.Empty;
    public string FileName { get; private set; } = string.Empty;
    public string MimeType { get; private set; } = string.Empty;
    public string AssociationType { get; private set; } = string.Empty;
    public DateTime UploadedAt { get; private set; }
    public string? UploadRequestHash { get; private set; }
    public int? DeletedByUserId { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public bool IsActive => DeletedAt is null;
    private Evidence() { }

    public static Evidence Create(long ticketId, Guid? knowledgeId, string fileId, string fileName, string mimeType, string associationType, int createdByUserId,
        Guid? evidenceId = null, string? uploadRequestHash = null)
    {
        if (createdByUserId <= 0) throw new DomainException("El usuario es requerido.");
        if (ticketId <= 0) throw new DomainException("TicketId es requerido.");
        var type = NormalizeType(associationType);
        ValidateAssociation(type, knowledgeId);
        if (fileId.Length != 24 || !fileId.All(Uri.IsHexDigit)) throw new DomainException("GridFsFileId debe contener 24 caracteres hexadecimales.");
        ValidateFileName(fileName);
        if (mimeType is not ("image/png" or "image/jpeg" or "image/gif" or "image/webp"))
            throw new DomainException("Se permiten imágenes PNG, JPEG, GIF y WebP.");
        return new Evidence
        {
            ImageEvidenceId = evidenceId ?? Guid.NewGuid(),
            UploadRequestHash = uploadRequestHash,
            CreatedByUserId = createdByUserId,
            TicketId = ticketId,
            ErrorKnowledgeId = knowledgeId,
            GridFsFileId = fileId,
            FileName = fileName.Trim(),
            MimeType = mimeType,
            AssociationType = type,
            UploadedAt = DateTime.UtcNow
        };
    }

    // Storage identity and MIME are immutable; metadata edits cannot redirect downloads.
    public void UpdateMetadata(string? fileName, string? associationType)
    {
        if (fileName is not null) ValidateFileName(fileName);
        var type = associationType is null ? AssociationType : NormalizeType(associationType);
        ValidateAssociation(type, ErrorKnowledgeId);
        if (type != AssociationType) throw new DomainException("No se puede trasladar una evidencia a otra etapa del incidente.");
        if (fileName is not null) FileName = fileName.Trim();
        AssociationType = type;
    }

    private static void ValidateFileName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || name.IndexOfAny(['/', '\\', '\r', '\n']) >= 0)
            throw new DomainException("FileName debe ser un nombre válido de hasta 255 caracteres.");
    }
    public static string NormalizeType(string? type)
    {
        var value = type?.Trim().ToUpperInvariant();
        if (value == "SOLUCION") value = "RESOLUTION";
        return value is "ERROR" or "CAUSE" or "RESOLUTION" ? value
            : throw new DomainException("AssociationType debe ser ERROR, CAUSE o RESOLUTION.");
    }

    private static void ValidateAssociation(string type, Guid? knowledgeId)
    {
        if (knowledgeId is null || knowledgeId == Guid.Empty)
            throw new DomainException("Todas las evidencias requieren el KnowledgeId del reporte técnico del incidente.");
    }

    public void Delete(int userId)
    {
        if (userId <= 0) throw new DomainException("El usuario es requerido.");
        DeletedByUserId = userId;
        DeletedAt = DateTime.UtcNow;
    }
}
