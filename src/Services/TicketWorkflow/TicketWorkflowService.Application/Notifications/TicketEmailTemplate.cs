using System.Net;

namespace TicketWorkflowService.Application.Notifications;

public sealed record TicketEmailContent(string Subject, string Html);

public static class TicketEmailTemplate
{
    public static TicketEmailContent Render(TicketNotification notice, TicketEmailRecipient recipient,
        string senderName, string? frontendBaseUrl)
    {
        var (headline, summary, action) = Describe(notice, recipient);
        var status = notice.StatusCode switch
        {
            "SOLICITUD" => "Solicitud", "EN_PROCESO" => "En proceso", "RESUELTO" => "Resuelto",
            "RECHAZADO" => "Rechazado", "CERRADO" => "Cerrado", "CANCELADO" => "Cancelado",
            _ => notice.StatusCode
        };
        if (notice.Kind == TicketNotificationKind.Deleted) status += " · baja administrativa";
        var reason = notice.Kind == TicketNotificationKind.Rejected
            ? $"<p><strong>Motivo del rechazo:</strong><br>{Encode(notice.Reason).Replace("\r\n", "\n").Replace("\n", "<br>")}</p>" : "";
        var link = TicketUrl(frontendBaseUrl, notice.CodeTicket);
        var button = link is null ? "" : $"""
            <p style="margin:24px 0"><a href="{Encode(link)}" style="background:#0078d4;color:#fff;padding:12px 18px;text-decoration:none;border-radius:4px">Ver incidente</a></p>
            """;
        var html = $"""
            <!doctype html><html lang="es"><body style="margin:0;background:#f7f8fa;font-family:Arial,sans-serif;color:#242424">
            <div style="max-width:600px;margin:24px auto;background:#fff;border:1px solid #eee;padding:24px">
            <p style="font-size:13px;color:#606060">{Encode(senderName)}</p>
            <h1 style="font-size:22px;color:#0078d4">{Encode(headline)}</h1>
            <p>Hola, {Encode(recipient.RecipientName)}.</p><p>{Encode(summary)}</p>
            <table style="border-collapse:collapse;width:100%;text-align:left;font-size:14px">
            <tr><th style="padding:8px 0">Incidente</th><td>{Encode(notice.CodeTicket)}</td></tr>
            <tr><th style="padding:8px 0">Título</th><td>{Encode(notice.Title)}</td></tr>
            <tr><th style="padding:8px 0">Acción realizada por</th><td>{Encode(notice.ActorDisplayName ?? $"Usuario #{notice.ActorUserId}")}</td></tr>
            <tr><th style="padding:8px 0">Estado al confirmar la acción</th><td>{Encode(status)}</td></tr>
            </table>{reason}<p><strong>Siguiente paso:</strong> {Encode(action)}</p>{button}
            <hr style="border:0;border-top:1px solid #eee"><p style="font-size:12px;color:#666">Notificación automática de una acción confirmada. Consulta el sistema para conocer el estado más reciente del incidente.</p>
            </div></body></html>
            """;
        var subject = $"[{senderName}] {headline} · {notice.CodeTicket}";
        return new(new string(subject.Where(c => !char.IsControl(c)).ToArray()), html);
    }

    public static string? TicketUrl(string? frontendBaseUrl, string code)
    {
        if (string.IsNullOrWhiteSpace(frontendBaseUrl)) return null;
        if (!Uri.TryCreate(frontendBaseUrl, UriKind.Absolute, out var root) ||
            (root.Scheme != Uri.UriSchemeHttp && root.Scheme != Uri.UriSchemeHttps) ||
            root.UserInfo.Length > 0 || root.Query.Length > 0 || root.Fragment.Length > 0)
            throw new InvalidOperationException("FrontendBaseUrl debe ser una URL HTTP/HTTPS del frontend, sin credenciales, consulta ni fragmento.");
        return root.AbsoluteUri.TrimEnd('/') + "/tickets/" + Uri.EscapeDataString(code);
    }

    private static (string Headline, string Summary, string Action) Describe(TicketNotification n, TicketEmailRecipient recipient)
        => n.Kind switch
        {
            TicketNotificationKind.Created => ("Nuevo ticket recibido", "Se registró una solicitud pendiente de revisión.", "Revisa el reporte y aprueba o rechaza la solicitud."),
            TicketNotificationKind.Approved => ("Solicitud aprobada", "Se aprobó la atención de tu incidente.", "Puedes consultar su avance. La atención continuará con la asignación del responsable."),
            TicketNotificationKind.Rejected when !string.IsNullOrWhiteSpace(n.Reason) => ("Solicitud rechazada", "La solicitud fue rechazada por administración.", "Revisa el motivo del rechazo en el sistema."),
            TicketNotificationKind.Rejected => throw new InvalidOperationException("El correo de rechazo debe incluir el motivo."),
            TicketNotificationKind.Assigned => ("Ticket en atención", "El incidente se asignó a un desarrollador.",
                recipient.RecipientUserId == n.DeveloperUserId ? "Revisa el reporte inicial y documenta el diagnóstico y la solución." : "Puedes consultar el avance de la atención en el sistema."),
            TicketNotificationKind.Reassigned => ("Asignación actualizada", "Eres el nuevo responsable del incidente.", "Revisa el reporte y la documentación existente para continuar su atención."),
            TicketNotificationKind.RootCauseRecorded => ("Diagnóstico registrado", "El responsable registró la causa raíz del incidente.", "Puedes consultar el diagnóstico. El incidente continúa en atención."),
            TicketNotificationKind.SolutionRecorded => ("Solución registrada", "El responsable documentó una solución aplicada.", "Puedes consultar la solución. Recibirás otra notificación cuando esté lista para tu revisión y aceptación."),
            TicketNotificationKind.Resolved => ("Ticket solucionado", "El incidente se marcó como resuelto y está listo para revisión.",
                recipient.RecipientUserId == n.RequesterUserId ? "Revisa la solución y, si resolvió el problema, acéptala para cerrar el incidente." : "Supervisa la revisión de la solución y el cierre del incidente."),
            TicketNotificationKind.Closed => ("Solución aceptada: ticket cerrado", "Se aceptó la solución y el incidente quedó cerrado.", "Puedes consultar el cierre y la documentación registrada."),
            TicketNotificationKind.Deleted => ("Solicitud dada de baja", "Se dio de baja administrativamente una solicitud pendiente de revisión.", "La solicitud ya no requiere revisión ni asignación."),
            _ => throw new InvalidOperationException("No existe contenido para esta notificación.")
        };

    private static string Encode(string? value) => WebUtility.HtmlEncode(value ?? "");
}
