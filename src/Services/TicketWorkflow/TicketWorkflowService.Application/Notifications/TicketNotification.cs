using TicketWorkflowService.Application.Common;

namespace TicketWorkflowService.Application.Notifications;

public enum TicketNotificationKind { Created, Approved, Rejected, Assigned, Reassigned, RootCauseRecorded, SolutionRecorded, Resolved, Closed, Deleted }

public interface ITicketNotifier
{
    Task Notify(TicketNotification notification);
    Task NotifyKnowledge(string code, int actorUserId, bool causeAdded, bool solutionAdded);
}

public sealed class TicketNotification
{
    public TicketNotificationKind Kind { get; set; }
    public string CodeTicket { get; set; } = "";
    public string Title { get; set; } = "";
    public string StatusCode { get; set; } = "";
    public int RequesterUserId { get; set; }
    public int ActorUserId { get; set; }
    public int? DeveloperUserId { get; set; }
    public string? Reason { get; set; }
    public string? ActorDisplayName { get; set; }
    public static TicketNotification From(TicketDto ticket, TicketNotificationKind kind, int actorUserId, int? developerUserId = null)
        => new() { Kind=kind,CodeTicket=ticket.CodeTicket,Title=ticket.Title,StatusCode=ticket.Status,
            RequesterUserId=ticket.CreatedByUserId,ActorUserId=actorUserId,
            DeveloperUserId=developerUserId ?? ticket.AssignedDeveloperId,Reason=ticket.RejectionReason };

}

public sealed class TicketEmailRecipient
{
    public int RecipientUserId { get; set; }
    public string RecipientEmail { get; set; } = "";
    public string RecipientName { get; set; } = "";
    public string RecipientRole { get; set; } = "";
}

public sealed record NotificationAudience(IReadOnlyList<int> UserIds, bool Administrators);

public static class TicketNotificationPolicy
{
    public static NotificationAudience Audience(TicketNotification notification) => notification.Kind switch
    {
        TicketNotificationKind.Created or TicketNotificationKind.Deleted => new([], true),
        TicketNotificationKind.Approved or TicketNotificationKind.Rejected or TicketNotificationKind.RootCauseRecorded
            or TicketNotificationKind.SolutionRecorded => new([notification.RequesterUserId], false),
        TicketNotificationKind.Assigned => new([notification.RequesterUserId, Developer(notification)],
            notification.ActorUserId == notification.DeveloperUserId),
        TicketNotificationKind.Reassigned or TicketNotificationKind.Closed => new([Developer(notification)], false),
        TicketNotificationKind.Resolved => new([notification.RequesterUserId], true),
        _ => throw new InvalidOperationException("El evento no tiene una política de notificación.")
    };

    private static int Developer(TicketNotification notification)
        => notification.DeveloperUserId is > 0 ? notification.DeveloperUserId.Value
            : throw new InvalidOperationException("La notificación requiere el responsable de esa acción.");
}
