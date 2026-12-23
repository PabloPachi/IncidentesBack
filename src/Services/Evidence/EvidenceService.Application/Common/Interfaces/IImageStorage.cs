namespace EvidenceService.Application.Common.Interfaces;

public interface IImageStorage
{
    Task<string> UploadAsync(string fileName, string mimeType, Stream content, CancellationToken cancellationToken);
    Task<Stream> OpenReadAsync(string fileId, CancellationToken cancellationToken);
    Task DeleteAsync(string fileId, CancellationToken cancellationToken);
}
