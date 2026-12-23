using TicketWorkflowService.Domain.Enums;
using TicketWorkflowService.Domain.Exceptions;
namespace TicketWorkflowService.Domain.Entities;

public sealed record StatusChange(TicketStatus? PreviousStatus, TicketStatus NewStatus, int ChangedByUserId, string? Comment, DateTime ChangedAt);

public sealed class Ticket
{
    public long TicketId { get; private set; }
    public string CodeTicket { get; private set; } = "";
    public string Title { get; private set; } = "";
    public string TechnicalError { get; private set; } = "";
    public Guid ErrorKnowledgeId { get; private set; }
    public TicketStatus CurrentStatus { get; private set; }
    public int CreatedByUserId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public int? ReviewedByAdminId { get; private set; }
    public DateTime? ReviewedAt { get; private set; }
    public string? RejectionReason { get; private set; }
    public int? AssignedDeveloperId { get; private set; }
    public DateTime? AssignedAt { get; private set; }
    public int? ClosedByUserId { get; private set; }
    public DateTime? ClosedAt { get; private set; }
    private DateTime? updatedAt;
    public DateTime? PersistedUpdatedAt { get; private set; }
    public DateTime? UpdatedAt { get => updatedAt; private set { updatedAt = value; PersistedUpdatedAt = value; } }
    private void Touch(DateTime now)
    {
        var next = new DateTime(now.Ticks / TimeSpan.TicksPerMillisecond * TimeSpan.TicksPerMillisecond, now.Kind);
        updatedAt = PersistedUpdatedAt is { } previous && next <= previous ? previous.AddMilliseconds(1) : next;
    }
    public int? DeletedByUserId { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public bool IsActive => DeletedAt is null;
    public bool AssignmentChanged { get; private set; }
    public int? AssignmentChangedByUserId { get; private set; }
    public TicketStatus PersistedStatus { get; private set; }
    public int? PersistedAssignedDeveloperId { get; private set; }
    private readonly List<StatusChange> changes = [];
    public IReadOnlyList<StatusChange> Changes => changes.AsReadOnly();
    private Ticket() { }

    public static Ticket Create(int creator, string title, string technicalError)
    {
        RequireUser(creator);
        var value = new Ticket { 
            CreatedByUserId = creator,
            ErrorKnowledgeId = Guid.NewGuid(),
            CodeTicket = "TICK-" + Guid.NewGuid().ToString("N")[..25].ToUpperInvariant(),
            CurrentStatus = TicketStatus.Solicitud, 
            CreatedAt = DateTime.UtcNow, 
            PersistedStatus = TicketStatus.Solicitud
        };
        if (string.IsNullOrWhiteSpace(technicalError)) throw new DomainException("El error técnico inicial es requerido.");
        value.TechnicalError = technicalError.Trim();
        value.Update(title);
        value.changes.Add(new(null, TicketStatus.Solicitud, creator, null, value.CreatedAt));
        return value;
    }

    public static Ticket Rehydrate(long ticketId, string codeTicket, string title, string technicalError,
        TicketStatus currentStatus, int createdByUserId, DateTime createdAt, int? reviewedByAdminId,
        DateTime? reviewedAt, string? rejectionReason, int? assignedDeveloperId, DateTime? assignedAt,
        int? closedByUserId, DateTime? closedAt, DateTime? updatedAt, int? deletedByUserId, DateTime? deletedAt, Guid errorKnowledgeId)
        => new()
        {
            TicketId = ticketId,
            ErrorKnowledgeId = errorKnowledgeId,
            CodeTicket = codeTicket,
            Title = title,
            TechnicalError = technicalError,
            CurrentStatus = currentStatus,
            CreatedByUserId = createdByUserId,
            CreatedAt = createdAt,
            ReviewedByAdminId = reviewedByAdminId,
            ReviewedAt = reviewedAt,
            RejectionReason = rejectionReason,
            AssignedDeveloperId = assignedDeveloperId,
            AssignedAt = assignedAt,
            ClosedByUserId = closedByUserId,
            ClosedAt = closedAt,
            updatedAt = updatedAt,
            PersistedUpdatedAt = updatedAt,
            DeletedByUserId = deletedByUserId,
            DeletedAt = deletedAt,
            PersistedStatus = currentStatus,
            PersistedAssignedDeveloperId = assignedDeveloperId
        };

    public void Update(string? title)
    {
        RequireStatus(TicketStatus.Solicitud);
        
        var t = (title ?? Title).Trim(); 

        
        if (t.Length is 0 or > 300) 
            throw new DomainException("El título es requerido y admite hasta 300 caracteres.");
        
        Title = t; Touch(DateTime.UtcNow);
    }
    public void Approve(int admin)
    {
        RequireStatus(TicketStatus.Solicitud); 
        RequireUser(admin);
        
        ReviewedByAdminId = admin; 
        ReviewedAt = DateTime.UtcNow; RejectionReason = null;
        
        Transition(TicketStatus.EnProceso, admin);
    }
    public void Reject(int admin, string reason)
    {
        RequireStatus(TicketStatus.Solicitud); RequireUser(admin);
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 1000) 
            throw new DomainException("El motivo de rechazo es requerido y admite hasta 1000 caracteres.");
        
        ReviewedByAdminId = admin; ReviewedAt = DateTime.UtcNow; RejectionReason = reason.Trim();
        
        Transition(TicketStatus.Rechazado, admin, RejectionReason);
    }
    public void Assign(int developer, int assignedBy)
    {
        RequireStatus(TicketStatus.EnProceso); RequireUser(developer); RequireUser(assignedBy);
        if (AssignedDeveloperId == developer) return;
        AssignedDeveloperId = developer; AssignedAt = DateTime.UtcNow; Touch(AssignedAt.Value);
        AssignmentChangedByUserId = assignedBy;
        AssignmentChanged = true;
    }
    public void Resolve(int developer, bool hasSolution)
    {
        RequireStatus(TicketStatus.EnProceso);
        if (AssignedDeveloperId is null || !hasSolution) 
            throw new DomainException("Debe asignar el incidente y registrar causa, error técnico y solución antes de resolver.");
        Transition(TicketStatus.Resuelto, developer);
    }
    public void AcceptSolution(int user)
    {
        RequireStatus(TicketStatus.Resuelto); 
        RequireUser(user);
        ClosedByUserId = user; 
        ClosedAt = DateTime.UtcNow;
        Transition(TicketStatus.Cerrado, user);
    }
    public void Delete(int user)
    {
        RequireStatus(TicketStatus.Solicitud);
        RequireUser(user);
        DeletedByUserId = user;
        DeletedAt = DateTime.UtcNow;
        Touch(DeletedAt.Value);
    }
    private void RequireStatus(TicketStatus status)
    {
        if (!IsActive || CurrentStatus != status) 
            throw new DomainException($"La operación requiere un ticket activo en {status.ToDatabase()}.");
    }
    private static void RequireUser(int user)
    { 
        if (user <= 0) 
        throw new DomainException("El usuario es requerido."); 
    }
    private void Transition(TicketStatus next, int user, string? comment = null)
    {
        RequireUser(user); 
        var now = DateTime.UtcNow;
        changes.Add(new(CurrentStatus, next, user, comment, now));
        CurrentStatus = next; Touch(now);
    }
    public void AcceptPersistence(Ticket persisted) {
        TicketId = persisted.TicketId;
        CodeTicket = persisted.CodeTicket;
        CurrentStatus = persisted.CurrentStatus;
        Title = persisted.Title;
        TechnicalError = persisted.TechnicalError;
        ErrorKnowledgeId = persisted.ErrorKnowledgeId;
        ReviewedByAdminId = persisted.ReviewedByAdminId;
        ReviewedAt = persisted.ReviewedAt;
        RejectionReason = persisted.RejectionReason;
        AssignedDeveloperId = persisted.AssignedDeveloperId;
        AssignedAt = persisted.AssignedAt;
        ClosedByUserId = persisted.ClosedByUserId;
        ClosedAt = persisted.ClosedAt;
        DeletedByUserId = persisted.DeletedByUserId;
        DeletedAt = persisted.DeletedAt;
        CreatedAt = persisted.CreatedAt;
        UpdatedAt = persisted.UpdatedAt;
        PersistedStatus = persisted.CurrentStatus;
        PersistedAssignedDeveloperId = persisted.AssignedDeveloperId;
        AssignmentChanged = false;
        changes.Clear();
    }
}
