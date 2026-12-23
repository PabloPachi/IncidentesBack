using System.Text.Json;
using System.Text.Json.Serialization;
using IdentityService.Application.Common.Interfaces;
using SharedKernel;

namespace IdentityService.Infrastructure.Persistence.Repositorie;

public sealed class JsonUserMenuProvider : IUserMenuProvider
{
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> menusByGroup;

    public JsonUserMenuProvider(string path)
    {
        List<Dictionary<string, MenuEntry[]>> groups;
        try
        {
            groups = JsonSerializer.Deserialize<List<Dictionary<string, MenuEntry[]>>>(File.ReadAllText(path))
                ?? throw new InvalidDataException("UserMenu.json debe contener un arreglo de grupos de menús.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("UserMenu.json no tiene el formato esperado.", ex);
        }

        var catalog = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            if (group is null || group.Count != 1)
                throw new InvalidDataException("Cada elemento de UserMenu.json debe contener un único grupo de menús.");

            var (name, entries) = group.Single();
            if (entries is null)
                throw new InvalidDataException($"El grupo '{name}' de UserMenu.json debe contener un arreglo de menús.");

            var keys = entries.Select(entry => ToNavigationKey(entry, name))
                .Distinct(StringComparer.Ordinal).ToArray();
            if (!catalog.TryAdd(name, Array.AsReadOnly(keys)))
                throw new InvalidDataException($"El grupo '{name}' está duplicado en UserMenu.json.");
        }

        foreach (var requiredGroup in new[] { "desarrollador", "solicitante", "admin" })
            if (!catalog.ContainsKey(requiredGroup))
                throw new InvalidDataException($"Falta el grupo '{requiredGroup}' en UserMenu.json.");

        menusByGroup = catalog;
    }

    public IReadOnlyList<string> GetForRole(string role)
    {
        var group = role.Trim().ToUpperInvariant() switch
        {
            Roles.Developer or "DEVELOPER" => "desarrollador",
            Roles.Requester => "solicitante",
            Roles.Admin => "admin",
            _ => null
        };
        return group is not null ? menusByGroup[group] : Array.Empty<string>();
    }

    private static string ToNavigationKey(MenuEntry? entry, string group)
    {
        if (entry is null || string.IsNullOrWhiteSpace(entry.Menu))
            throw new InvalidDataException($"Hay un menú sin nombre en el grupo '{group}' de UserMenu.json.");

        return entry.Menu.Trim().ToUpperInvariant() switch
        {
            "TODOS LOS INCIDENTES" => "incidentes",
            "MIS INCIDENTES" => "mis-incidentes",
            "ASIGNACIONES" => "asignaciones",
            "CAUSAS Y SOLUCIONES" => "causas",
            "REVISIONES" => "revisiones",
            _ => throw new InvalidDataException($"El menú '{entry.Menu}' de UserMenu.json no tiene una clave de navegación configurada.")
        };
    }

    private sealed class MenuEntry
    {
        [JsonPropertyName("menu_id"), JsonRequired]
        public int MenuId { get; init; }

        [JsonPropertyName("menu"), JsonRequired]
        public string Menu { get; init; } = string.Empty;

        [JsonPropertyName("descripcion"), JsonRequired]
        public string? Description { get; init; }

        [JsonPropertyName("dependencia"), JsonRequired]
        public int Dependency { get; init; }

        [JsonPropertyName("rol_id"), JsonRequired]
        public int RoleId { get; init; }

        [JsonPropertyName("rol"), JsonRequired]
        public string Role { get; init; } = string.Empty;
    }
}
