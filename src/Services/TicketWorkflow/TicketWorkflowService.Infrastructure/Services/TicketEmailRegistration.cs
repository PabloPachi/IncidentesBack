using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TicketWorkflowService.Application.Interfaces;
using TicketWorkflowService.Application.Notifications;
using TicketWorkflowService.Application.Queries;
using TicketWorkflowService.Infrastructure.Configuration;
using TicketWorkflowService.Infrastructure.Persistence;

namespace TicketWorkflowService.Infrastructure.Services;

public static class TicketEmailRegistration
{
    public static IServiceCollection AddTicketEmails(this IServiceCollection services,
        IConfiguration configuration, string? contentRoot = null)
    {
        // Both APIs reuse the existing TicketWorkflow SMTP configuration. No copied credentials.
        var path = configuration["TicketEmails:SettingsFile"];
        if (path is null && contentRoot is not null)
            path = Path.GetFullPath(Path.Combine(contentRoot, "../../TicketWorkflow/TicketWorkflowService.API/appsettings.json"));
        var shared = path is not null && File.Exists(path)
            ? new ConfigurationBuilder().AddJsonFile(path).Build() : null;
        services.Configure<EmailSettings>(options =>
        {
            shared?.GetSection("EmailSettings").Bind(options);
            configuration.GetSection("EmailSettings").Bind(options);
        });
        services.Configure<TicketEmailOptions>(options => options.FrontendBaseUrl =
            configuration["TicketEmails:FrontendBaseUrl"] ?? shared?["TicketEmails:FrontendBaseUrl"]);
        IdentityService.Infrastructure.DependencyInjection.AddUserDirectory(services);
        services.AddScoped<IEmailService, NativeSmtpEmailService>();
        services.AddScoped<ITicketReadStore, TicketReadStore>();
        services.AddScoped<ITicketNotifier, TicketEmailNotifier>();
        return services;
    }
}
