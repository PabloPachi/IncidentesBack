namespace IdentityService.Application.Common;
using System.ComponentModel.DataAnnotations;

/// <summary>Token de acceso emitido para una sesión autenticada.</summary>
public sealed record TokenDto(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    string TokenType,
    SessionDto Session
    );

/// <summary>Representación pública de un usuario.</summary>
public sealed record UserDto(
    int Id,
    string FullUsername,
    string Email,
    string Role,
    IReadOnlyList<string> Menu
    );

public sealed record SessionDto(
    int Id,
    string Email,
    string Role,
    IReadOnlyList<string> Menu
);


/// <summary>Credenciales para iniciar sesión.</summary>
public sealed record LoginDto
{
    [Required, EmailAddress, StringLength(254)]
    public required string Email { get; init; }

    [Required, StringLength(100, MinimumLength = 1)]
    public required string Password { get; init; }
}
