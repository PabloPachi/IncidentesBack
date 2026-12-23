namespace TicketWorkflowService.Infrastructure.Configuration;
public class EmailSettings
{
    public string SmtpServer { get; set; } = string.Empty;
    public int Port { get; set; }
    public string SenderName { get; set; } = string.Empty;
    public string SenderEmail { get; set; } = string.Empty;
    public string AppPassword { get; set; } = string.Empty; // Aquí va la contraseña de 16 caracteres de Google
}
