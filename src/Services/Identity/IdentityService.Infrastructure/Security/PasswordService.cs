using IdentityService.Application.Common.Interfaces;
using Microsoft.AspNetCore.Identity;
using IdentityService.Domain.Entities;

namespace IdentityService.Infrastructure.Security;

public sealed class PasswordService : IPasswordService
{
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(string password) =>
        _hasher.HashPassword(null!, password);


}
