using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Persistence;
using TicketWorkflowService.Domain.Repositories;
using TicketWorkflowService.Infrastructure.Persistence.Repositories;
using TicketWorkflowService.Infrastructure.Persistence;
using TicketWorkflowService.Application.Commands;
using TicketWorkflowService.Application.Queries;
using TicketWorkflowService.Application.Interfaces;
using TicketWorkflowService.Infrastructure.Configuration;
using TicketWorkflowService.Infrastructure.Services;

namespace TicketWorkflowService.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration
        )
    {
        services.AddSingleton<ISqlConnectionFactory,SqlConnectionFactory>();
        services.AddScoped<ITicketCommand,TicketCommands>();
        services.AddScoped<ITicketQueries,TicketQueries>();
        services.AddScoped<ITicketRepository,TicketRepository>();
        services.AddScoped<TicketWorkflowService.Application.Queries.ITicketReadStore, TicketReadStore>();
        services.AddScoped<ITicketAuditReadStore, TicketAuditReadStore>();

        services.AddTicketEmails(configuration);
        return services;
    }
}
