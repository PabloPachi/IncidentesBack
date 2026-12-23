namespace TicketWorkflowService.Domain.Enums;
public enum TicketStatus { Solicitud = 1, EnProceso = 2, Resuelto = 3, Rechazado = 4, Cerrado = 5, Cancelado = 6 }
public static class TicketStatusNames
{
    public static string ToDatabase(this TicketStatus status) => status switch
    {
        TicketStatus.Solicitud => "SOLICITUD", TicketStatus.EnProceso => "EN_PROCESO",
        TicketStatus.Resuelto => "RESUELTO", TicketStatus.Rechazado => "RECHAZADO",
        TicketStatus.Cerrado => "CERRADO", TicketStatus.Cancelado => "CANCELADO",
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };
}
