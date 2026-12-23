using IdentityService.Domain.Entities;

namespace IdentityService.Application.Common.Interfaces;

public interface IUserService
{
    Task<(User?, UserProfile?)> GetUserByEmail(string email);
    Task<UserDto?> GetUserByIdAsync(int id);
    Task<IReadOnlyList<UserDto>> GetUsersByRoleAsync(string role);
}
