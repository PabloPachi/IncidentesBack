using EvidenceService.API.Models;
using EvidenceService.Application.Commands;
using EvidenceService.Application.Commands.UpdateEvidence;
using EvidenceService.Application.Common;
using EvidenceService.Application.Common.Interfaces;
using EvidenceService.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EvidenceService.API.Controllers;

[ApiController]
[Route("api/evidence")]
[Authorize]
public sealed class EvidenceController(IEvidenceCommand commands, IEvidenceQueries queries) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? knowledgeId, [FromQuery] string? codeTicket, CancellationToken ct)
    {
        if (knowledgeId == Guid.Empty || knowledgeId.HasValue == !string.IsNullOrWhiteSpace(codeTicket))
            return BadRequest(new ProblemDetails { Status = 400, Detail = "Indique KnowledgeId o CodeTicket, exclusivamente uno." });
        var values = knowledgeId.HasValue ? await queries.List(knowledgeId.Value, ct) : await queries.ListByTicket(codeTicket!, ct);
        return Ok(values.Select(ToResponse).ToList());
    }

    [HttpPost]
    [Authorize(Roles = "SOLICITANTE,DESARROLLADOR,ADMIN")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ImageUploadPolicy.MaxBytes + 65536)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImageUploadPolicy.MaxBytes + 65536)]
    public async Task<IActionResult> Create([FromForm] UploadEvidenceRequest request, CancellationToken ct)
    {
        await using var content = request.File.OpenReadStream();
        var result = await commands.Create(request.KnowledgeId, request.CodeTicket, request.AssociationType,
            request.File.FileName, request.File.ContentType, content, ct, request.UploadId);
        return CreatedAtAction(nameof(GetById), new { evidenceId = result.ImageEvidenceId }, ToResponse(result));
    }

    [HttpGet("{evidenceId:guid}")]
    public async Task<IActionResult> GetById(Guid evidenceId, CancellationToken ct)
    {
        var result = await queries.Get(evidenceId, ct);
        return result is null ? NotFound() : Ok(ToResponse(result));
    }

    [HttpGet("{evidenceId:guid}/preview")]
    public async Task<IActionResult> Preview(Guid evidenceId, CancellationToken ct)
    {
        var result = await queries.Download(evidenceId, ct);
        Response.Headers.ContentDisposition = "inline";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Content, result.MimeType);
    }

    [HttpGet("{evidenceId:guid}/image")]
    public async Task<IActionResult> Download(Guid evidenceId, CancellationToken ct)
    {
        var result = await queries.Download(evidenceId, ct);
        return File(result.Content, result.MimeType, result.FileName);
    }

    [HttpPut("{evidenceId:guid}")]
    [Authorize(Roles = "SOLICITANTE,DESARROLLADOR,ADMIN")]
    public async Task<IActionResult> Update(Guid evidenceId, UpdateEvidenceDto request, CancellationToken ct)
        => Ok(ToResponse(await commands.Update(evidenceId, request, ct)));

    [HttpDelete("{evidenceId:guid}")]
    [Authorize(Roles = "SOLICITANTE,DESARROLLADOR,ADMIN")]
    public async Task<IActionResult> Delete(Guid evidenceId, CancellationToken ct)
    {
        await commands.Delete(evidenceId, ct);
        return NoContent();
    }

    private EvidenceResponse ToResponse(EvidenceDto value) => new(
        value.ImageEvidenceId, value.TicketId, value.ErrorKnowledgeId, value.FileName, value.MimeType, value.AssociationType,
        Url.Action(nameof(Preview), new { evidenceId = value.ImageEvidenceId })!,
        Url.Action(nameof(Download), new { evidenceId = value.ImageEvidenceId })!);
}
