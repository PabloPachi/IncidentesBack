using IdentityService.Application.Common.Interfaces;
using Microsoft.Extensions.Hosting;
using SharedKernel;

namespace IdentityService.Infrastructure.Persistence.Repositorie;

internal sealed class UserMenuStartupCheck(IUserMenuProvider menus) : IHostedService
{
    public Task StartAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        foreach (var role in new[] { Roles.Developer, Roles.Requester, Roles.Admin })
            menus.GetForRole(role);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
