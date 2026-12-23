using IdentityService.Application.Common;
using Microsoft.AspNetCore.Mvc;
using IdentityService.Application.Commands;
using Microsoft.AspNetCore.Authorization;
using IdentityService.API.Security;
using IdentityService.Application.Common.Interfaces;

namespace IdentityService.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class IdentityController(IAuthCommand authCommand, IUserMenuProvider menus) : ControllerBase
{


    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginDto request, CancellationToken ct)
    {     
        var token = await authCommand.LoginAsync(request,ct);
        var cookieOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = !HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment(),
            SameSite = SameSiteMode.Lax,
            Path = "/",
            IsEssential = true,
            Expires = token.ExpiresAt.UtcDateTime
        };
        Response.Cookies.Append("X-Access-Token", token.AccessToken, cookieOptions);
        return Ok(token.Session);
    }

    [HttpGet("check-session")]
    [Authorize]
    public IActionResult CheckSession()
    {
        if (!SessionClaimsReader.TryRead(User, out var session)) return Unauthorized();
        Response.Headers.CacheControl = "no-store";
        var currentSession = session!;
        // El JSON es la fuente actual de navegación, incluso para cookies emitidas anteriormente.
        return Ok(currentSession with { Menu = menus.GetForRole(currentSession.Role) });
    }

    [HttpPost("logout")]
    public IActionResult Logout()
    {
        Response.Cookies.Delete("X-Access-Token", new CookieOptions { Path = "/", SameSite = SameSiteMode.Lax, Secure = !HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment(), HttpOnly = true });
        return NoContent();
    }

}
