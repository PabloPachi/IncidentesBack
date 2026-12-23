using EvidenceService.Application.Common;
using EvidenceService.Application.Common.Interfaces;
using EvidenceService.Application.Commands.UpdateEvidence;
using EvidenceService.Domain.Entities;
using EvidenceService.Domain.Exceptions;
using EvidenceService.Domain.Repositories;
using Microsoft.Extensions.Logging;
using SharedKernel;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EvidenceService.Application.Commands;

public sealed class EvidenceCommands(
    IEvidenceRepository repository,
    IImageStorage storage,
    ILogger<EvidenceCommands> logger,
    ICurrentUser user,
    ITicketAccess ticketAccess) : IEvidenceCommand
{
    public async Task<EvidenceDto> Create(Guid? knowledgeId, string? codeTicket, string associationType, string fileName,
        string mimeType, Stream content, CancellationToken ct, Guid? uploadId = null)
    {
        var type = Evidence.NormalizeType(associationType);
        if (knowledgeId is null || knowledgeId == Guid.Empty || uploadId == Guid.Empty)
            throw new DomainException("KnowledgeId es requerido y UploadId no puede ser vacío.");
        var ticketId = await repository.GetTicketIdAsync(knowledgeId, codeTicket, ct)
            ?? throw new KeyNotFoundException("El ticket o conocimiento asociado no existe o no coincide.");
        await ticketAccess.EnsureEvidenceByTicketAsync(ticketId, true, type, ct);
        using var buffer = new MemoryStream();
        var bytes = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(bytes, ct)) > 0)
        {
            if (buffer.Length + read > ImageUploadPolicy.MaxBytes)
                throw new DomainException("La imagen supera el límite de 10 MiB.");
            await buffer.WriteAsync(bytes.AsMemory(0, read), ct);
        }
        var detectedMime = ImageUploadPolicy.DetectMimeType(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
        if (!string.Equals(detectedMime, mimeType, StringComparison.OrdinalIgnoreCase))
            throw new DomainException("El tipo MIME no coincide con el contenido de la imagen.");
        Evidence.Create(ticketId, knowledgeId, new string('0', 24), fileName, detectedMime, type, user.Id);

        var id = uploadId ?? Guid.NewGuid();
        var contentHash = Convert.ToHexString(SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)));
        var requestHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(
            new { ticketId, knowledgeId, type, fileName = fileName.Trim(), detectedMime, userId = user.Id, contentHash }))));
        var previous = await repository.GetUploadAsync(id, ct);
        if (previous is not null)
        {
            if (previous.CreatedByUserId != user.Id || previous.UploadRequestHash != requestHash || !previous.IsActive)
                throw new InvalidOperationException("UploadId ya se utilizó para otra carga o la evidencia fue eliminada.");
            return EvidenceDto.From(previous);
        }

        buffer.Position = 0;
        var fileId = await storage.UploadAsync(fileName, detectedMime, buffer, ct);
        try
        {
            var evidence = Evidence.Create(ticketId, knowledgeId, fileId, fileName, detectedMime, type, user.Id, id, requestHash);
            var persisted = await repository.AddAsync(evidence, ct);
            if (persisted.GridFsFileId != fileId) await Compensate(fileId);
            return EvidenceDto.From(persisted);
        }
        catch
        {
            // A lost COMMIT response is ambiguous: check the stable upload ID before
            // deleting anything, otherwise a successfully saved evidence could lose its file.
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            Evidence? confirmed;
            try { confirmed = await repository.GetUploadAsync(id, recovery.Token); }
            catch (Exception error)
            {
                logger.LogError(error, "Carga {UploadId} pendiente de reconciliación SQL/GridFS: {FileId}", id, fileId);
                throw;
            }
            if (confirmed is not null && confirmed.CreatedByUserId == user.Id && confirmed.UploadRequestHash == requestHash && confirmed.IsActive)
            {
                if (confirmed.GridFsFileId != fileId) await Compensate(fileId);
                return EvidenceDto.From(confirmed);
            }
            if (confirmed?.GridFsFileId != fileId) await Compensate(fileId);
            throw;
        }
    }

    public async Task<EvidenceDto> Update(Guid id, UpdateEvidenceDto request, CancellationToken ct)
    {
        var evidence = await repository.GetByIdAsync(id, ct) ?? throw new KeyNotFoundException("La evidencia no existe.");
        await EnsureWriteAccess(evidence, ct);
        evidence.UpdateMetadata(request.FileName, request.AssociationType);
        await repository.UpdateAsync(evidence, ct);
        return EvidenceDto.From(evidence);
    }

    public async Task Delete(Guid id, CancellationToken ct)
    {
        var evidence = await repository.GetByIdAsync(id, ct) ?? throw new KeyNotFoundException("La evidencia no existe.");
        await EnsureWriteAccess(evidence, ct);
        evidence.Delete(user.Id);
        await repository.DeleteAsync(evidence, ct);
    }

    private Task EnsureWriteAccess(Evidence evidence, CancellationToken ct)
        => ticketAccess.EnsureEvidenceByTicketAsync(evidence.TicketId, true, evidence.AssociationType, ct);

    private async Task Compensate(string fileId)
    {
        using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try { await storage.DeleteAsync(fileId, cleanup.Token); }
        catch (Exception error) { logger.LogError(error, "No se pudo compensar el archivo GridFS {FileId}", fileId); }
    }
}
