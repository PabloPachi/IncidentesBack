using IdentityService.Application.Common.Interfaces;
using IdentityService.Infrastructure.Persistence.Repositorie;
using IdentityService.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IdentityService.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddUserDirectory();
        services.AddHostedService<UserMenuStartupCheck>();
        services.AddSingleton<IPasswordService, PasswordService>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        return services;
    }

    // Reuse the same external-user adapter without registering authentication or SMTP again.
    public static IServiceCollection AddUserDirectory(this IServiceCollection services)
    {
        services.AddSingleton<IUserService, IdentityRepository>();
        services.AddSingleton<IUserMenuProvider>(_ => new JsonUserMenuProvider(
            Path.Combine(AppContext.BaseDirectory, "Persistence", "Repositorie", "UserMenu.json")));
        return services;
    }

    [Obsolete("Usa AddInfrastructure() para igualar TicketWorkflow.")]
    public static IServiceCollection AddIdentityInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
        => services.AddInfrastructure(configuration);
}
