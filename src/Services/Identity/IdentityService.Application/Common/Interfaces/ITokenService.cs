using IdentityService.Domain.Entities;

namespace IdentityService.Application.Common.Interfaces;

public interface ITokenService
{
    (string Token, DateTimeOffset ExpiresAt) CreateToken(User user, string role, IReadOnlyList<string> menu);
}
