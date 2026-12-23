using ErrorKnowledgeService.Application.Commands;
using ErrorKnowledgeService.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ErrorKnowledgeService.API.Controllers;

[ApiController]
[Route("api/knowledge")]
[Authorize]
public sealed class KnowledgeController(IKnowledgeCommands commands, IKnowledgeQueries queries) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string codeTicket, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(codeTicket)) return BadRequest(new ProblemDetails { Status = 400, Detail = "CodeTicket es requerido." });
        return Ok(await queries.List(codeTicket, ct));
    }

    [HttpPost]
    [Authorize(Roles = "DESARROLLADOR,ADMIN")]
    public async Task<IActionResult> Create([FromBody] CreateKnowledgeDto request, CancellationToken ct)
    {
        var result = await commands.Create(request, ct);
        return CreatedAtAction(nameof(GetById), new { knowledgeId = result.ErrorKnowledgeId }, result);
    }

    [HttpGet("{knowledgeId:guid}")]
    public async Task<IActionResult> GetById(Guid knowledgeId, CancellationToken ct)
    {
        var result = await queries.Get(knowledgeId, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPut("{knowledgeId:guid}")]
    [Authorize(Roles = "SOLICITANTE,DESARROLLADOR,ADMIN")]
    public async Task<IActionResult> Update(Guid knowledgeId, [FromBody] UpdateKnowledgeDto request, CancellationToken ct)
        => Ok(await commands.Update(knowledgeId, request, ct));

    [HttpDelete("{knowledgeId:guid}")]
    [Authorize(Roles = "DESARROLLADOR,ADMIN")]
    public async Task<IActionResult> Delete(Guid knowledgeId, CancellationToken ct)
    {
        await commands.Delete(knowledgeId, ct);
        return NoContent();
    }
}
