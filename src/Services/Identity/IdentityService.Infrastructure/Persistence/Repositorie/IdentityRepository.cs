using IdentityService.Application.Common;
using IdentityService.Application.Common.Interfaces;
using IdentityService.Domain.Entities;
using SharedKernel;
namespace IdentityService.Infrastructure.Persistence.Repositorie;

// Replace this adapter with the external identity service when it is available.
public sealed class IdentityRepository(IUserMenuProvider menus) : IUserService
{
    public Task<(User?, UserProfile?)> GetUserByEmail(string email)
    {
        var users = Users();
        var user = users.FirstOrDefault(x => x.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
        if (user is null) return Task.FromResult<(User?, UserProfile?)>((null, null));
        var menu = menus.GetForRole(user.Role);
        return Task.FromResult<(User?, UserProfile?)>((user, new UserProfile(user.Id, user.Role, menu)));
    }

    public Task<UserDto?> GetUserByIdAsync(int id)
    {
        var users = Users();
        var user = users.FirstOrDefault(x => x.Id.Equals(id));
        if (user is null) return Task.FromResult<UserDto?>(null);
        var menu = menus.GetForRole(user.Role);
        return Task.FromResult<UserDto?>(new UserDto(user.Id, user.FullUsername, user.Email, user.Role, menu));
    }
    public Task<IReadOnlyList<UserDto>> GetUsersByRoleAsync(string role)
        => Task.FromResult<IReadOnlyList<UserDto>>(Users().Where(user => user.IsActive && user.Role==role)
            .Select(user => new UserDto(user.Id,user.FullUsername,user.Email,user.Role,menus.GetForRole(user.Role))).ToList());

    private static User[] Users() => [
            User.Create(1, "Ramiro", "psep.ramiro@gmail.com", Roles.Developer, "contraseña"),
            User.Create(2, "Carlos", "psep.carlos@gmail.com", Roles.Requester, "contraseña"),
            User.Create(3, "Brandon", "psep.brandon@gmail.com", Roles.Developer, "contraseña"),
            User.Create(4, "Danner", "psep.danner@gmail.com", Roles.Admin, "contraseña"),
            User.Create(5, "Juan", "psep.juan@gmail.com", Roles.Requester, "contraseña")
        ];
}
