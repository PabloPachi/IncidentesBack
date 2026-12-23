using System.Net.Mail;
using IdentityService.Domain.Exceptions;

namespace IdentityService.Domain.Entities;


public class User
{
    public int Id { get; private set; }
    public string FullUsername { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public string Role { get; private set; } = string.Empty;

    private User() { }

    public static User Create(int id, string fullUsername, string email,string role, string passwordHash)
    {   
        if(string.IsNullOrWhiteSpace(fullUsername))
        {
            throw new DomainException("El nombre de usuario completo es requerido");
        }
        if (string.IsNullOrWhiteSpace(email) || !MailAddress.TryCreate(email, out _))
        {
            throw new DomainException("El email no es válido");
        }
        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new DomainException("La contraseña es requerida");
        }
        if(string.IsNullOrWhiteSpace(role))
        {
            throw new DomainException("El rol es requerido");
        }
      
        return new User
        {
            Id = id,
            FullUsername = fullUsername.Trim(),
            Email  = email.Trim(),
            PasswordHash = passwordHash,
            Role = NormalizeRole(role),
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };

    }

    public void ChangeRole(string newRole)
    {
        if(string.IsNullOrWhiteSpace(newRole))
        {
            throw new DomainException("Rol nuevo requerido");
        }
        Role = NormalizeRole(newRole);
    }
    private static string NormalizeRole(string role) => role.Trim().ToUpperInvariant() switch
    {
        SharedKernel.Roles.Requester => SharedKernel.Roles.Requester,
        SharedKernel.Roles.Developer => SharedKernel.Roles.Developer,
        SharedKernel.Roles.Admin => SharedKernel.Roles.Admin,
        _ => throw new DomainException("Rol no válido.")
    };
    public void Deactivate() => IsActive = false;
}
