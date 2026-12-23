using ErrorKnowledgeService.Application.Commands;
using ErrorKnowledgeService.Application.Queries;
using ErrorKnowledgeService.Domain.Repositories;
using ErrorKnowledgeService.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using TicketWorkflowService.Infrastructure.Services;
using Persistence;
namespace ErrorKnowledgeService.Infrastructure;
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, string? contentRoot = null)
    {
        services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
        services.AddScoped<IKnowledgeRepository, KnowledgeRepository>();
        services.AddScoped<IKnowledgeCommands, KnowledgeCommands>();
        services.AddScoped<IKnowledgeQueries,KnowledgeQueries>();
        services.AddScoped<ErrorKnowledgeService.Application.Queries.IKnowledgeReadStore, KnowledgeReadStore>();
        services.AddScoped<SharedKernel.ITicketAccess, SqlTicketAccess>();
        services.AddTicketEmails(configuration, contentRoot);
        return services;
    }
}
