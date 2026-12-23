using System.Security.Claims;
using System.Text;
using System.Text.Json;
using IdentityService.API.Security;
using IdentityService.API.Controllers;
using IdentityService.Application.Common;
using IdentityService.Application.Commands;
using IdentityService.Domain.Entities;
using IdentityService.Infrastructure.Persistence.Repositorie;
using IdentityService.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SharedKernel;

var count = 0;
var path = Path.Combine(AppContext.BaseDirectory, "Persistence", "Repositorie", "UserMenu.json");
var original = File.ReadAllBytes(path);
var json = Encoding.UTF8.GetString(original);
var menus = new JsonUserMenuProvider(path);

void Check(string name, Action action)
{
    action();
    Console.WriteLine($"PASS: {name}");
    count++;
}

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

void CheckFixture(string name, string fixture, Action<JsonUserMenuProvider> assertion)
{
    Check(name, () =>
    {
        var temporary = Path.Combine(Path.GetTempPath(), $"psep-menu-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(temporary, fixture);
            assertion(new JsonUserMenuProvider(temporary));
        }
        finally { File.Delete(temporary); }
    });
}

Check("El archivo de menús se incluye en la salida con todos sus campos", () =>
{
    using var document = JsonDocument.Parse(json);
    var expected = new[] { "menu_id", "menu", "descripcion", "dependencia", "rol_id", "rol" };
    Require(document.RootElement.ValueKind == JsonValueKind.Array, "Se cambió la raíz del archivo.");
    foreach (var group in document.RootElement.EnumerateArray())
        foreach (var item in group.EnumerateObject().Single().Value.EnumerateArray())
            Require(item.EnumerateObject().Select(p => p.Name).SequenceEqual(expected), "Se cambiaron los campos del archivo.");
});

Check("Desarrollador obtiene únicamente los menús de su grupo", () =>
    Require(menus.GetForRole(Roles.Developer).SequenceEqual(["incidentes", "asignaciones", "causas"]), "Menús de desarrollador incorrectos."));
Check("Solicitante obtiene Mis incidentes", () =>
    Require(menus.GetForRole(Roles.Requester).SequenceEqual(["mis-incidentes"]), "Menús de solicitante incorrectos."));
Check("Administrador conserva su rol y sus cuatro menús", () =>
    Require(menus.GetForRole(Roles.Admin).SequenceEqual(["incidentes", "asignaciones", "revisiones", "causas"]), "Menús de administrador incorrectos."));
Check("Un rol desconocido no recibe menús", () =>
    Require(menus.GetForRole("DESCONOCIDO").Count == 0, "Se concedieron menús a un rol desconocido."));

CheckFixture("Los valores de JSON determinan los menús, sin listas alternativas por rol",
    json.Replace("MIS INCIDENTES", "REVISIONES"),
    provider => Require(provider.GetForRole(Roles.Requester).SequenceEqual(["revisiones"]), "Se ignoró el archivo JSON."));

Check("Catálogos inválidos se rechazan sin menús de respaldo", () =>
{
    foreach (var invalid in new[] { "not json", "[]", json.Replace("MIS INCIDENTES", "MENU SIN TRADUCCION"), json.Replace("\"menu_id\"", "\"campo_incorrecto\"") })
    {
        var temporary = Path.Combine(Path.GetTempPath(), $"psep-menu-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(temporary, invalid);
            var rejected = false;
            try { _ = new JsonUserMenuProvider(temporary); }
            catch (InvalidDataException) { rejected = true; }
            Require(rejected, "Se aceptó un catálogo inválido.");
        }
        finally { File.Delete(temporary); }
    }
});

Check("Un archivo faltante no concede menús por defecto", () =>
{
    var rejected = false;
    try { _ = new JsonUserMenuProvider(Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.json")); }
    catch (FileNotFoundException) { rejected = true; }
    Require(rejected, "Se ignoró un archivo faltante.");
});

var repository = new IdentityRepository(menus);
var settings = new JwtOptions { Key = new string('k', 64), Issuer = "identity.checks", Audience = "identity.checks" };
var tokens = new JwtTokenService(Options.Create(settings));
var command = new LoginCommandHandler(tokens, repository);
Check("check-session usa el JSON aunque la cookie contenga menús anteriores", () =>
{
    var principal = new ClaimsPrincipal(new ClaimsIdentity([
        new Claim("sub", "2"), new Claim("email", "psep.carlos@gmail.com"),
        new Claim("rol", Roles.Requester), new Claim("menu", "menu-anterior")
    ], "test"));
    var controller = new IdentityController(command, menus)
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = principal } }
    };
    var result = controller.CheckSession() as OkObjectResult;
    Require(result?.Value is SessionDto session && session.Menu.SequenceEqual(["mis-incidentes"]), "Se devolvieron menús antiguos del token.");
});
foreach (var (id, email, role) in new[] {
    (1, "psep.ramiro@gmail.com", Roles.Developer), (2, "psep.carlos@gmail.com", Roles.Requester),
    (3, "psep.brandon@gmail.com", Roles.Developer), (4, "psep.danner@gmail.com", Roles.Admin), (5, "psep.juan@gmail.com", Roles.Requester)
})
{
    var (_, profile) = await repository.GetUserByEmail(email);
    var byId = await repository.GetUserByIdAsync(id);
    var login = await command.LoginAsync(new() { Email = email, Password = "contraseña" }, CancellationToken.None);
    var validation = await new JsonWebTokenHandler().ValidateTokenAsync(login.AccessToken, new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Key)),
        ValidIssuer = settings.Issuer, ValidAudience = settings.Audience,
        ValidateLifetime = true, NameClaimType = "sub", RoleClaimType = "rol"
    });
    Check($"Usuario {id}: perfil, consulta por ID, login y claims de sesión coinciden", () =>
    {
        Require(profile?.Role == role && byId?.Role == role && login.Session.Role == role, "Se alteró el rol del usuario.");
        Require(profile!.Menu.SequenceEqual(menus.GetForRole(role)) && byId!.Menu.SequenceEqual(profile.Menu), "Las consultas usan menús diferentes.");
        Require(validation.IsValid, "El JWT no se pudo validar.");
        Require(SessionClaimsReader.TryRead(new ClaimsPrincipal(validation.ClaimsIdentity), out var session), "No se pudieron leer los claims.");
        Require(session!.Id == id && session.Menu.SequenceEqual(profile.Menu), "check-session no coincide con el perfil.");
        Require(login.Session.Menu.SequenceEqual(profile.Menu), "El contrato de login cambió.");
    });
}

Check("La lectura no reescribe el archivo de menús", () =>
    Require(original.SequenceEqual(File.ReadAllBytes(path)), "El adaptador modificó el archivo JSON."));
Console.WriteLine($"{count} checks passed.");
