using EvidenceService.Application.Commands;
using EvidenceService.Application.Queries;
using Microsoft.Extensions.DependencyInjection;

namespace EvidenceService.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<EvidenceCommands>();
        services.AddScoped<EvidenceQueries>();
        return services;
    }
}
