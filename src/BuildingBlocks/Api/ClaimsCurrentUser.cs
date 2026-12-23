using SharedKernel;
using Microsoft.AspNetCore.Http;
namespace Psep.Api;

public sealed class ClaimsCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public int Id => int.TryParse(accessor.HttpContext?.User.FindFirst("sub")?.Value, out var id)
        && id > 0 ? id : throw new ForbiddenException("El token no contiene un usuario válido.");
    public string Role => accessor.HttpContext?.User.FindFirst("rol")?.Value ?? "";
}
