namespace SharedKernel;

public static class Roles
{
    public const string Requester = "SOLICITANTE";
    public const string Developer = "DESARROLLADOR";
    public const string Admin = "ADMIN";
}

public interface ICurrentUser
{
    int Id { get; }
    string Role { get; }
}

public sealed class ForbiddenException(string message = "No tiene permiso para esta operación.") : Exception(message);

public static class Access
{
    public static void RequireRole(this ICurrentUser user, params string[] roles)
    {
        if (user.Id <= 0 || !roles.Contains(user.Role)) throw new ForbiddenException();
    }
    public static void RequireOwner(this ICurrentUser user, int owner)
    {
        user.RequireRole(Roles.Requester, Roles.Admin);
        if (user.Role != Roles.Admin && user.Id != owner) throw new ForbiddenException();
    }
}

// Application port: attachments and knowledge use the same incident permissions.
public interface ITicketAccess
{
    Task EnsureKnowledgeCreateByCodeAsync(string code, CancellationToken cancellationToken);
    Task EnsureKnowledgeUpdateAsync(Guid knowledgeId, CancellationToken cancellationToken);
    Task EnsureByCodeAsync(string code, bool write, CancellationToken cancellationToken);
    Task EnsureByKnowledgeAsync(Guid knowledgeId, bool write, CancellationToken cancellationToken);
    Task EnsureEvidenceByTicketAsync(long ticketId, bool write, string associationType, CancellationToken cancellationToken);
}
