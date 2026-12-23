using EvidenceService.Domain.Exceptions;
namespace EvidenceService.Application.Common;

public static class ImageUploadPolicy
{
    public const int MaxBytes = 10 * 1024 * 1024;
    // Validate bytes as well as the client-supplied content type.
    public static string DetectMimeType(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith(new byte[] {137,80,78,71,13,10,26,10})) return "image/png";
        if (data.Length >= 3 && data[0] == 255 && data[1] == 216 && data[2] == 255) return "image/jpeg";
        if (data.StartsWith("GIF87a"u8) || data.StartsWith("GIF89a"u8)) return "image/gif";
        if (data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) && data.Slice(8,4).SequenceEqual("WEBP"u8)) return "image/webp";
        throw new DomainException("El contenido no tiene una firma de imagen admitida.");
    }
}
