using TicketWorkflowService.Domain.Entities;
using TicketWorkflowService.Domain.Enums;
namespace TicketWorkflowService.Application.Common;
public sealed record TicketDto(string CodeTicket, string Title, string TechnicalError, string Status,
    int CreatedByUserId, DateTime CreatedAt, int? ReviewedByAdminId, DateTime? ReviewedAt, string? RejectionReason,
    int? AssignedDeveloperId, DateTime? AssignedAt, int? ClosedByUserId, DateTime? ClosedAt, DateTime? UpdatedAt, Guid ErrorKnowledgeId)
{
    public static TicketDto From(Ticket t) => new(t.CodeTicket, t.Title, t.TechnicalError, t.CurrentStatus.ToDatabase(),
        t.CreatedByUserId, t.CreatedAt, t.ReviewedByAdminId, t.ReviewedAt, t.RejectionReason,
        t.AssignedDeveloperId, t.AssignedAt, t.ClosedByUserId, t.ClosedAt, t.UpdatedAt, t.ErrorKnowledgeId);
}
