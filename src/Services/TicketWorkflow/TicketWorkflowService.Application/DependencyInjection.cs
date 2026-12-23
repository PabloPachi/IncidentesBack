using TicketWorkflowService.Application.Commands;
using TicketWorkflowService.Application.Queries;
using Microsoft.Extensions.DependencyInjection;

namespace TicketWorkflowService.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<TicketCommands>();
        services.AddScoped<TicketQueries>();
        return services;
    }
}
