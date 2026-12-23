
using IdentityService.Application.Common;
namespace IdentityService.Application.Commands;

public interface IAuthCommand
{
    Task<TokenDto> LoginAsync(LoginDto request, CancellationToken ct);   
    Task<UserDto?> AuthMeAsync(int id, CancellationToken ct);
}
