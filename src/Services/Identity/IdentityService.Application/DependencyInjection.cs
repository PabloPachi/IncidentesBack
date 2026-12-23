using IdentityService.Application.Commands;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityService.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthCommand, LoginCommandHandler>();

        return services;
    }

    [Obsolete("Usa AddApplication() para igualar TicketWorkflow.")]
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services)
        => services.AddApplication();
}
