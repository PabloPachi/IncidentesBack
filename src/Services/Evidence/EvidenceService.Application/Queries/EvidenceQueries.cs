using EvidenceService.Application.Common;
using EvidenceService.Application.Common.Interfaces;
using SharedKernel;
namespace EvidenceService.Application.Queries;

public sealed record EvidenceDownload(Stream Content, string FileName, string MimeType);

public sealed class EvidenceQueries(IEvidenceReadStore store, ITicketAccess access, IImageStorage storage) : IEvidenceQueries
{
    public async Task<EvidenceDto?> Get(Guid id, CancellationToken ct)
    {
        var value = await store.Get(id, ct);
        if (value is not null) await access.EnsureEvidenceByTicketAsync(value.TicketId, false, "ERROR", ct);
        return value;
    }

    public async Task<IReadOnlyList<EvidenceDto>> List(Guid knowledgeId, CancellationToken ct)
    {
        await access.EnsureByKnowledgeAsync(knowledgeId, false, ct);
        return await store.List(knowledgeId, ct);
    }
    public async Task<IReadOnlyList<EvidenceDto>> ListByTicket(string codeTicket, CancellationToken ct)
    {
        await access.EnsureByCodeAsync(codeTicket, false, ct);
        return await store.ListByTicket(codeTicket, ct);
    }

    public async Task<EvidenceDownload> Download(Guid id, CancellationToken ct)
    {
        var value = await store.GetFile(id, ct) ?? throw new KeyNotFoundException("La evidencia no existe.");
        await access.EnsureEvidenceByTicketAsync(value.TicketId, false, "ERROR", ct);
        return new(await storage.OpenReadAsync(value.GridFsFileId, ct), value.FileName, value.MimeType);
    }
}
