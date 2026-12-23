using ErrorKnowledgeService.Application.Commands;
using ErrorKnowledgeService.Application.Queries;
using Microsoft.Extensions.DependencyInjection;

namespace ErrorKnowledgeService.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<KnowledgeCommands>();
        services.AddScoped<KnowledgeQueries>();
        return services;
    }
}
