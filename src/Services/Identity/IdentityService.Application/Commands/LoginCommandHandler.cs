using IdentityService.Application.Common;
using IdentityService.Application.Common.Interfaces;
using IdentityService.Domain.Exceptions;

namespace IdentityService.Application.Commands;

public sealed class LoginCommandHandler(ITokenService tokens, IUserService userService) : IAuthCommand
{
    public async Task<TokenDto> LoginAsync(LoginDto request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(request.Email)) throw new DomainException("El correo es requerido.");
        if (string.IsNullOrWhiteSpace(request.Password)) throw new DomainException("La contraseña es requerida.");

        var (user, profile) = await userService.GetUserByEmail(request.Email.Trim());
        if (user == null || !user.IsActive)
            throw new UnauthorizedAccessException("Credenciales inválidas.");
        if (user.PasswordHash != request.Password)
            throw new UnauthorizedAccessException("Credenciales inválidas.");
        if (profile == null)
            throw new DomainException("No se encontro un perfil para este usuario intentelo mas tarde");

        var token = tokens.CreateToken(user, profile.Role, profile.Menu);
        return new TokenDto(token.Token, token.ExpiresAt, "Bearer",
            new SessionDto(user.Id, user.Email, profile.Role, profile.Menu));
    }

    public async Task<UserDto?> AuthMeAsync(int id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return await userService.GetUserByIdAsync(id);
    }
}
