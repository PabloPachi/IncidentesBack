using EvidenceService.Application.Common.Interfaces;
using MongoDB.Bson;
using MongoDB.Driver.GridFS;
using Microsoft.Extensions.Logging;
namespace EvidenceService.Infrastructure.Storage;

public sealed class MongoImageStorage(IGridFSBucket bucket, ILogger<MongoImageStorage> logger) : IImageStorage
{
    public async Task<string> UploadAsync(string fileName, string mimeType, Stream content, CancellationToken cancellationToken)
    {
        var id = ObjectId.GenerateNewId();
        try
        {
            await bucket.UploadFromStreamAsync(id, fileName, content,
                new GridFSUploadOptions { Metadata = new BsonDocument("contentType", mimeType) }, cancellationToken);
            return id.ToString();
        }
        catch
        {
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            try { await bucket.DeleteAsync(id, cleanup.Token); }
            catch (Exception error) { logger.LogError(error, "No se pudo limpiar la carga incompleta GridFS {FileId}", id); }
            throw;
        }
    }
    public async Task<Stream> OpenReadAsync(string fileId, CancellationToken cancellationToken)
    {
        try { return await bucket.OpenDownloadStreamAsync(ObjectId.Parse(fileId), cancellationToken: cancellationToken); }
        catch (GridFSFileNotFoundException error) { throw new KeyNotFoundException("La imagen no existe en MongoDB.", error); }
    }
    public Task DeleteAsync(string fileId, CancellationToken cancellationToken)
        => bucket.DeleteAsync(ObjectId.Parse(fileId), cancellationToken);
}
