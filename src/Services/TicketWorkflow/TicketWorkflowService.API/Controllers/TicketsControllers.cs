using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TicketWorkflowService.Application.Commands;
using TicketWorkflowService.Application.Commands.DtoCommands;
using TicketWorkflowService.Application.Queries;
namespace TicketWorkflowService.API.Controllers;

[ApiController]
[Route("api/tickets")]
[Authorize]
public sealed class TicketsController(ITicketCommand commands, ITicketQueries queries) : ControllerBase
{


    [HttpGet]
    public async Task<IActionResult> GetTickets(CancellationToken ct) => Ok(await queries.List(ct));

    [HttpGet("user/{userId:int}")]
    [Authorize(Roles = "SOLICITANTE,ADMIN")]
    public async Task<IActionResult> GetTicketsByUserId(int userId, CancellationToken ct)
        => Ok(await queries.ListByUser(userId, ct));

    [HttpGet("{codeTicket}")]
    public async Task<IActionResult> GetTicket(string codeTicket, CancellationToken ct)
    {
        var result = await queries.Get(codeTicket, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("{codeTicket}/audit")]
    public async Task<IActionResult> GetAudit(string codeTicket, CancellationToken ct)
        => Ok(await queries.GetAudit(codeTicket, ct));

    [HttpPost]
    [Authorize(Roles = "SOLICITANTE,ADMIN")]
    public async Task<IActionResult> CreateTicket(CreateTicketDto request, CancellationToken ct)
    {
        var result = await commands.Create(request, ct);
        return CreatedAtAction(nameof(GetTicket), new { codeTicket = result.CodeTicket }, result);
    }

    [HttpPut("{codeTicket}")]
    [Authorize(Roles = "SOLICITANTE,ADMIN")]
    public async Task<IActionResult> UpdateTicket(string codeTicket, UpdateTicketDto request, CancellationToken ct)
        => Ok(await commands.Update(codeTicket, request, ct));

    [HttpPut("{codeTicket}/approve")]
    [HttpPut("{codeTicket}/start-progress")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Approve(string codeTicket, CancellationToken ct)
        => Ok(await commands.Approve(codeTicket, ct));

    [HttpPut("{codeTicket}/reject")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Reject(string codeTicket, RejectRequest request, CancellationToken ct)
        => Ok(await commands.Reject(codeTicket, request.Reason, ct));

    [HttpPut("{codeTicket}/assign")]
    [Authorize(Roles = "DESARROLLADOR,ADMIN")]
    public async Task<IActionResult> Assign(string codeTicket, AssignRequest request, CancellationToken ct)
        => Ok(await commands.Assign(codeTicket, request.DeveloperId, ct));

    [HttpPut("{codeTicket}/resolve")]
    [Authorize(Roles = "DESARROLLADOR,ADMIN")]
    public async Task<IActionResult> Resolve(string codeTicket, CancellationToken ct)
        => Ok(await commands.Resolve(codeTicket, ct));

    [HttpPut("{codeTicket}/accept-solution")]
    [Authorize(Roles = "SOLICITANTE,ADMIN")]
    public async Task<IActionResult> Accept(string codeTicket, CancellationToken ct)
        => Ok(await commands.AcceptSolution(codeTicket, ct));

    [HttpDelete("{codeTicket}")]
    [Authorize(Roles = "SOLICITANTE,ADMIN")]
    public async Task<IActionResult> DeleteTicket(string codeTicket, CancellationToken ct)
    {
        await commands.Delete(codeTicket, ct);
        return NoContent();
    }

    public sealed record RejectRequest(string Reason);
    public sealed record AssignRequest(int DeveloperId);
}
