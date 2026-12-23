using TicketWorkflowService.Application.Interfaces;
using Microsoft.Extensions.Options; // Para leer configuraciones de appsettings.json
using TicketWorkflowService.Infrastructure.Configuration; // Para acceder a la clase EmailSettings
using System.Net;
using System.Net.Mail;
namespace TicketWorkflowService.Infrastructure.Services;


public sealed class NativeSmtpEmailService : IEmailService
{
    private readonly EmailSettings _settings;

    public NativeSmtpEmailService(IOptions<EmailSettings> emailSettings)
    {
        _settings = emailSettings.Value;
    }

     public async Task SendEmailAsync(string to, string subject, string body)
    {
        using var mensaje = new MailMessage
        {
            From = new MailAddress(_settings.SenderEmail, _settings.SenderName),
            Subject = subject,
            Body = body,
            IsBodyHtml = true
        };
        mensaje.To.Add(new MailAddress(to));

        using var cliente = new SmtpClient(_settings.SmtpServer, _settings.Port)
        {
            EnableSsl = true,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(_settings.SenderEmail, _settings.AppPassword)
        };

        await cliente.SendMailAsync(mensaje);
    }
}
