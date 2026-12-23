using System.Net.Mail;
using IdentityService.Application.Common;
using IdentityService.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SharedKernel;
using TicketWorkflowService.Application.Interfaces;
using TicketWorkflowService.Application.Notifications;
using TicketWorkflowService.Application.Queries;
using TicketWorkflowService.Infrastructure.Configuration;

namespace TicketWorkflowService.Infrastructure.Services;

public sealed class TicketEmailOptions
{
    public string? FrontendBaseUrl { get; set; }
}

public sealed class TicketEmailNotifier(IEmailService email, IUserService users, ITicketReadStore tickets,
    IOptions<EmailSettings> settings, IOptions<TicketEmailOptions> options,
    ILogger<TicketEmailNotifier> logger) : ITicketNotifier
{
    public async Task NotifyKnowledge(string code, int actorUserId, bool causeAdded, bool solutionAdded)
    {
        if (!causeAdded && !solutionAdded) return;
        try
        {
            var ticket = await tickets.Get(code, CancellationToken.None)
                ?? throw new KeyNotFoundException("El incidente de la documentación no está disponible.");
            if (causeAdded) await Notify(TicketNotification.From(ticket, TicketNotificationKind.RootCauseRecorded, actorUserId));
            if (solutionAdded) await Notify(TicketNotification.From(ticket, TicketNotificationKind.SolutionRecorded, actorUserId));
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "La documentación de {Code} se guardó, pero no se pudo notificar por correo", code);
        }
    }

    // Called after persistence. An email failure never changes the business result.
    public async Task Notify(TicketNotification notice)
    {
        try
        {
            var audience = TicketNotificationPolicy.Audience(notice);
            var recipients = new Dictionary<string, UserDto>(StringComparer.OrdinalIgnoreCase);
            foreach (var id in audience.UserIds.Distinct())
            {
                var contact = await users.GetUserByIdAsync(id);
                if (contact is null)
                {
                    logger.LogWarning("No se encontró el destinatario {UserId} del correo {Kind} de {Code}", id, notice.Kind, notice.CodeTicket);
                    continue;
                }
                if (id == notice.DeveloperUserId && contact.Role != Roles.Developer)
                {
                    logger.LogWarning("El responsable {UserId} de {Code} no tiene rol desarrollador", id, notice.CodeTicket);
                    continue;
                }
                Add(contact);
            }
            if (audience.Administrators)
            {
                var admins = await users.GetUsersByRoleAsync(Roles.Admin);
                if (admins.Count == 0) logger.LogWarning("No hay administradores para notificar {Kind} de {Code}", notice.Kind, notice.CodeTicket);
                foreach (var admin in admins.Where(admin => admin.Id != notice.ActorUserId && admin.Role == Roles.Admin)) Add(admin);
            }
            var actor = await users.GetUserByIdAsync(notice.ActorUserId);
            notice.ActorDisplayName = actor?.FullUsername ?? $"Usuario #{notice.ActorUserId}";
            foreach (var (address, recipient) in recipients)
            {
                try
                {
                    var content = TicketEmailTemplate.Render(notice, new TicketEmailRecipient
                    {
                        RecipientUserId=recipient.Id, RecipientName=recipient.FullUsername,
                        RecipientEmail=address, RecipientRole=recipient.Role
                    }, string.IsNullOrWhiteSpace(settings.Value.SenderName) ? "Psep" : settings.Value.SenderName,
                        options.Value.FrontendBaseUrl);
                    await email.SendEmailAsync(address, content.Subject, content.Html);
                }
                catch (Exception error)
                {
                    logger.LogWarning(error, "La acción {Kind} de {Code} se guardó; falló el correo al usuario {UserId}",
                        notice.Kind, notice.CodeTicket, recipient.Id);
                }
            }

            void Add(UserDto contact)
            {
                if (!MailAddress.TryCreate(contact.Email, out var address))
                {
                    logger.LogWarning("El usuario {UserId} no tiene un correo válido para {Code}", contact.Id, notice.CodeTicket);
                    return;
                }
                recipients.TryAdd(address.Address, contact);
            }
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "La acción {Kind} de {Code} se guardó, pero no se pudo preparar el correo", notice.Kind, notice.CodeTicket);
        }
    }
}
