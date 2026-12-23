using System.Security.Claims;
using System.Text.Json;
using IdentityService.Application.Common;

namespace IdentityService.API.Security;

public static class SessionClaimsReader
{
    public static bool TryRead(ClaimsPrincipal principal, out SessionDto? session)
    {
        session = null;
        if (!int.TryParse(principal.FindFirst("sub")?.Value, out var id) || id <= 0)
            return false;

        var email = principal.FindFirst("email")?.Value;
        var role = principal.FindFirst("rol")?.Value;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(role)) return false;

        var menu = new List<string>();
        foreach (var claim in principal.FindAll("menu"))
        {
            // Los validadores JWT pueden expandir un arreglo JSON en varios claims.
            // Se admiten ambas representaciones para las sesiones ya emitidas.
            if (claim.Value.TrimStart().StartsWith('['))
            {
                try
                {
                    var entries = JsonSerializer.Deserialize<string[]>(claim.Value);
                    if (entries is null || entries.Any(string.IsNullOrWhiteSpace)) return false;
                    menu.AddRange(entries);
                }
                catch (JsonException) { return false; }
            }
            else if (!string.IsNullOrWhiteSpace(claim.Value)) menu.Add(claim.Value);
        }

        session = new SessionDto(id, email, role, menu.Distinct(StringComparer.Ordinal).ToArray());
        return true;
    }
}
