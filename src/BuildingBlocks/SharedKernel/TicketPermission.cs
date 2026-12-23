namespace SharedKernel;

// The same rules serve the access query and writes inside a SQL transaction.
public sealed record TicketPermission(int CreatedByUserId, int? AssignedDeveloperId, string CurrentStatus)
{
    public void EnsureRead(ICurrentUser user)
    {
        user.RequireRole(Roles.Requester, Roles.Developer, Roles.Admin);
        if (user.Role == Roles.Requester) user.RequireOwner(CreatedByUserId);
    }

    public void EnsureTechnicalErrorWrite(ICurrentUser user)
    {
        if (CurrentStatus == "SOLICITUD") { user.RequireOwner(CreatedByUserId); return; }
        EnsureDocumentationWrite(user);
    }

    public void EnsureDocumentationWrite(ICurrentUser user)
    {
        user.RequireRole(Roles.Developer, Roles.Admin);
        if (user.Role == Roles.Developer && AssignedDeveloperId != user.Id) throw new ForbiddenException();
        if (CurrentStatus != "EN_PROCESO")
            throw new InvalidOperationException("La documentación técnica solo puede modificarse en EN_PROCESO.");
    }

    public void EnsureEvidenceWrite(ICurrentUser user, string associationType)
    {
        if (associationType == "ERROR" && CurrentStatus == "SOLICITUD")
            user.RequireOwner(CreatedByUserId);
        else EnsureDocumentationWrite(user);
    }
}
