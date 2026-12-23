using System.Data;
using System.Text.RegularExpressions;
using Dapper;
using ErrorKnowledgeService.Application.Commands;
using ErrorKnowledgeService.Infrastructure.Persistence.Repositories;
using EvidenceService.Application.Commands;
using EvidenceService.Application.Commands.UpdateEvidence;
using EvidenceService.Application.Common.Interfaces;
using EvidenceService.Application.Queries;
using EvidenceService.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;
using Persistence;
using MongoDB.Driver;
using MongoDB.Driver.GridFS;
using EvidenceService.Infrastructure.Storage;
using SharedKernel;
using TicketWorkflowService.Application.Notifications;
using TicketWorkflowService.Application.Interfaces;
using TicketWorkflowService.Infrastructure.Services;
using TicketWorkflowService.Infrastructure.Configuration;
using IdentityService.Infrastructure.Persistence.Repositorie;
using Microsoft.Extensions.Options;
using TicketWorkflowService.Application.Commands;
using TicketWorkflowService.Domain.Entities;
using TicketWorkflowService.Domain.Enums;
using TicketWorkflowService.Infrastructure.Persistence;
using TicketWorkflowService.Infrastructure.Persistence.Repositories;

var ct = CancellationToken.None;
var database = "Psep_Checks_" + Guid.NewGuid().ToString("N");
var settings = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("PSEP_TEST_SQL")
    ?? "Server=localhost;Integrated Security=true;TrustServerCertificate=true;Connect Timeout=30");
settings.InitialCatalog = "master";
await using var master = new SqlConnection(settings.ConnectionString);
await master.OpenAsync(ct);
await master.ExecuteAsync($"CREATE DATABASE [{database}]");
var count = 0;
var mongoUsed = false;
var mongoClient = new MongoClient(Environment.GetEnvironmentVariable("PSEP_TEST_MONGO") ?? "mongodb://localhost:27017/?serverSelectionTimeoutMS=30000");
try
{
    settings.InitialCatalog = database;
    var factory = new TestConnectionFactory(settings.ConnectionString);
    using var sql = factory.CreateConnection();
    sql.Open();
    foreach (var file in new[] { "0001_CreateTables.sql", "0002_FixImmutableTicketTriggers.sql", "0003_TicketReportsAndEvidenceLifecycle.sql" })
    {
        var script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Database", file))
            .Replace("USE Psep;", $"USE [{database}];");
        foreach (var batch in Regex.Split(script, @"^GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
            if (!string.IsNullOrWhiteSpace(batch)) await sql.ExecuteAsync(batch);
    }

    // Exercise an upgrade from the previous deployed catalog and Description column.
    await sql.ExecuteAsync("ALTER TABLE dbo.Tickets ADD Description NVARCHAR(MAX) NULL");
    await sql.ExecuteAsync("ALTER TABLE dbo.ImageEvidences ALTER COLUMN ErrorKnowledgeId UNIQUEIDENTIFIER NULL");
    await sql.ExecuteAsync("""
        DISABLE TRIGGER dbo.TR_ImageEvidences_ValidateTicket ON dbo.ImageEvidences;
        DELETE dbo.EvidenceAssociationTypes;
        INSERT dbo.EvidenceAssociationTypes VALUES (1,'INITIAL_REPORT',N'Inicial'),(2,'ERROR',N'Error'),(3,'CAUSE',N'Causa');
        INSERT dbo.Tickets(CodeTicket,Title,Description,CreatedByUserId) VALUES
            ('LEGACY-A',N'Inicial',N'Reporte conservado',99),('LEGACY-B',N'Otro',N'Reporte original',99);
        INSERT dbo.ErrorKnowledge(TicketId,TechnicalError,LoggedByUserId)
            SELECT TicketId,N'Detalle previo',99 FROM dbo.Tickets WHERE CodeTicket='LEGACY-B';
        INSERT dbo.ImageEvidences(ImageEvidenceId,TicketId,ErrorKnowledgeId,CreatedByUserId,GridFsFileId,FileName,MimeType,AssociationTypeId)
            SELECT 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa',TicketId,NULL,99,'aaaaaaaaaaaaaaaaaaaaaaaa',N'legacy.png','image/png',1
            FROM dbo.Tickets WHERE CodeTicket='LEGACY-A';
        ENABLE TRIGGER dbo.TR_ImageEvidences_ValidateTicket ON dbo.ImageEvidences;
        """);
    for (var repeat = 0; repeat < 2; repeat++)
    {
        var upgrade = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Database", "0003_TicketReportsAndEvidenceLifecycle.sql"))
            .Replace("USE Psep;", $"USE [{database}];");
        foreach (var batch in Regex.Split(upgrade, @"^GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
            if (!string.IsNullOrWhiteSpace(batch)) await sql.ExecuteAsync(batch);
    }
    const string triggerDefinitions = """
        SELECT OBJECT_DEFINITION(object_id) FROM sys.triggers
        WHERE name IN ('TR_ErrorKnowledge_ValidateTicket','TR_ImageEvidences_ValidateTicket')
        ORDER BY name
        """;
    var lifecycleRules=(await sql.QueryAsync<string>(triggerDefinitions)).ToArray();
    var immutableFix=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Database","0002_FixImmutableTicketTriggers.sql"))
        .Replace("USE Psep;",$"USE [{database}];");
    foreach(var batch in Regex.Split(immutableFix,@"^GO\s*$",RegexOptions.Multiline | RegexOptions.IgnoreCase))
        if(!string.IsNullOrWhiteSpace(batch)) await sql.ExecuteAsync(batch);
    Check("Reaplicar 0002 conserva el reporte en SOLICITUD y las reglas actuales de evidencias",
        lifecycleRules.SequenceEqual(await sql.QueryAsync<string>(triggerDefinitions)));

    Check("Migración es repetible y elimina descripción independiente", await sql.ExecuteScalarAsync<int>(
        "SELECT COUNT(*) FROM sys.columns WHERE object_id=OBJECT_ID('dbo.Tickets') AND name='Description'") == 0);
    Check("Migración conserva descripciones y enlaza evidencias al mismo reporte", await sql.ExecuteScalarAsync<int>("""
        SELECT COUNT(*) FROM dbo.ImageEvidences e JOIN dbo.ErrorKnowledge k ON k.ErrorKnowledgeId=e.ErrorKnowledgeId AND k.TicketId=e.TicketId
        JOIN dbo.EvidenceAssociationTypes a ON a.AssociationTypeId=e.AssociationTypeId
        WHERE e.GridFsFileId='aaaaaaaaaaaaaaaaaaaaaaaa' AND a.Code='ERROR' AND k.TechnicalError=N'Reporte conservado'
        """) == 1);
    Check("Migración conserva los dos textos anteriores cuando eran distintos", await sql.ExecuteScalarAsync<int>("""
        SELECT COUNT(*) FROM dbo.ErrorKnowledge k JOIN dbo.Tickets t ON t.TicketId=k.TicketId
        WHERE t.CodeTicket='LEGACY-B' AND k.TechnicalError LIKE N'%Reporte original%' AND k.TechnicalError LIKE N'%Detalle previo%'
        """) == 1);

    foreach (var file in new[] { "0004_RemoveUnusedTicketFields.sql", "0005_TicketAudit.sql" })
    {
        var script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Database", file))
            .Replace("USE Psep;", $"USE [{database}];");
        foreach (var batch in Regex.Split(script, @"^GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
            if (!string.IsNullOrWhiteSpace(batch)) await sql.ExecuteAsync(batch);
    }

    var requester = new TestUser(2, Roles.Requester);
    var otherRequester = new TestUser(5, Roles.Requester);
    var admin = new TestUser(4, Roles.Admin);
    var developer = new TestUser(3, Roles.Developer);
    var otherDeveloper = new TestUser(1, Roles.Developer);
    var tickets = new TicketRepository(factory);
    var reads = new TicketReadStore(factory);
    var users = new IdentityRepository(new JsonUserMenuProvider(Path.Combine(AppContext.BaseDirectory, "Persistence", "Repositorie", "UserMenu.json")));
    var requesterEmail = (await users.GetUserByIdAsync(2))!.Email;
    var developerEmail = (await users.GetUserByIdAsync(3))!.Email;
    var adminEmail = (await users.GetUserByIdAsync(4))!.Email;
    var otherDeveloperEmail = (await users.GetUserByIdAsync(1))!.Email;
    var mail = new CheckEmailService();
    var notifier = new TicketEmailNotifier(mail, users, reads, Options.Create(new EmailSettings { SenderName = "Psep" }),
        Options.Create(new TicketEmailOptions { FrontendBaseUrl = "http://localhost:4200" }), NullLogger<TicketEmailNotifier>.Instance);
    var emailsAfterCommit = true;
    mail.BeforeSend = async message =>
    {
        var code = message.Subject[(message.Subject.LastIndexOf(" · ", StringComparison.Ordinal) + 3)..];
        using var checkConnection = factory.CreateConnection();
        emailsAfterCommit &= await checkConnection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.Tickets t JOIN dbo.ErrorKnowledge k ON k.TicketId=t.TicketId WHERE t.CodeTicket=@code", new { code }) == 1;
    };
    var requesterTickets = new TicketCommands(new TicketRepository(factory), requester, notifier);
    var adminTickets = new TicketCommands(new TicketRepository(factory), admin, notifier);
    var developerTickets = new TicketCommands(new TicketRepository(factory), developer, notifier);
    var knowledgeRepo = new KnowledgeRepository(factory, developer);
    var knowledgeReads = new KnowledgeReadStore(factory);
    KnowledgeCommands Knowledge(ICurrentUser user) => new(new KnowledgeRepository(factory, user), user, new SqlTicketAccess(factory, user), notifier);
    var evidenceRepo = new EvidenceRepository(factory, developer);
    var evidenceReads = new EvidenceReadStore(factory);
    var storage = new TestImageStorage();
    EvidenceCommands Evidence(ICurrentUser user) => new(new EvidenceRepository(factory, user), storage, NullLogger<EvidenceCommands>.Instance,
        user, new SqlTicketAccess(factory, user));
    EvidenceQueries EvidenceQuery(ICurrentUser user) => new(evidenceReads, new SqlTicketAccess(factory, user), storage);
    var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aD1sAAAAASUVORK5CYII=");

    await sql.ExecuteAsync("""
        CREATE OR ALTER TRIGGER dbo.TR_Test_FailInitialReport ON dbo.ErrorKnowledge AFTER INSERT AS
        BEGIN IF EXISTS(SELECT 1 FROM inserted WHERE TechnicalError=N'FAIL-INITIAL')
            THROW 50027,N'Falla de prueba del reporte inicial',1; END
        """);
    await Throws<SqlException>("Falla de reporte revierte ticket e historial en la misma transacción", () => requesterTickets.Create(
        new() { Title = "Atomicidad", TechnicalError = "FAIL-INITIAL" }, ct));
    Check("No quedan tickets huérfanos tras una creación fallida", await sql.ExecuteScalarAsync<int>(
        "SELECT COUNT(*) FROM dbo.Tickets WHERE Title=N'Atomicidad'") == 0);
    await sql.ExecuteAsync("DROP TRIGGER dbo.TR_Test_FailInitialReport");
    Check("No se envía correo cuando falla la operación principal", mail.Attempts.Count == 0);
    var created = await requesterTickets.Create(new() { Title = "Incidente", TechnicalError = "Detalle" }, ct);
    Check("Crear notifica únicamente a administración", mail.Attempts.Count == 1 && mail.Attempts[0].To == adminEmail && mail.Attempts[0].Subject.Contains("Nuevo ticket"));
    Check("El ticket crea automáticamente su reporte técnico", created.ErrorKnowledgeId != Guid.Empty &&
        (await knowledgeReads.Get(created.ErrorKnowledgeId, ct))?.TechnicalError == "Detalle");
    var ticket = (await tickets.GetByCodeAsync(created.CodeTicket, ct))!;
    var id = ticket.TicketId;
    Check("Creación usa el trigger y genera exactamente un historial inicial",
        await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.TicketStatusHistory WHERE TicketId=@id", new { id }) == 1);
    Check("Lectura obtiene SOLICITUD sin columnas antiguas", (await reads.Get(created.CodeTicket, ct))?.Status == "SOLICITUD");
    await Throws<ForbiddenException>("Solicitante no crea conocimiento técnico", () => Knowledge(requester).Create(
        new() { CodeTicket = created.CodeTicket, TechnicalError = "Error" }, ct));
    await Throws<InvalidOperationException>("Conocimiento no se crea en SOLICITUD", () => Knowledge(admin).Create(
        new() { CodeTicket = created.CodeTicket, TechnicalError = "Error" }, ct));

    var beforeMinor = mail.Attempts.Count;
    await Knowledge(requester).Update(created.ErrorKnowledgeId, new() { TechnicalError = "Reporte actualizado" }, ct);
    Check("Editar el reporte no genera correos por cambios menores", mail.Attempts.Count == beforeMinor);
    Check("Solicitante puede editar su reporte en SOLICITUD", (await knowledgeReads.Get(created.ErrorKnowledgeId, ct))?.TechnicalError == "Reporte actualizado");
    await Throws<ForbiddenException>("Solicitante no puede registrar causa ni solución", () => Knowledge(requester).Update(
        created.ErrorKnowledgeId, new() { RootCause = "No permitido" }, ct));
    await Throws<ForbiddenException>("Otro solicitante no modifica el reporte", () => Knowledge(otherRequester).Update(
        created.ErrorKnowledgeId, new() { TechnicalError = "No permitido" }, ct));
    var initial = await Evidence(requester).Create(created.ErrorKnowledgeId, created.CodeTicket, "ERROR", "initial.png", "image/png", new MemoryStream(png), ct);
    Check("Reporte inicial almacena TicketId y KnowledgeId del reporte", initial.TicketId == id && initial.ErrorKnowledgeId == created.ErrorKnowledgeId);
    mongoUsed = true;
    var bucket = new GridFSBucket(mongoClient.GetDatabase(database), new GridFSBucketOptions { BucketName = "evidenceImages" });
    var mongoStorage = new MongoImageStorage(bucket, NullLogger<MongoImageStorage>.Instance);
    var mongoCommands = new EvidenceCommands(new EvidenceRepository(factory, requester), mongoStorage, NullLogger<EvidenceCommands>.Instance, requester, new SqlTicketAccess(factory, requester));
    var mongoImage = await mongoCommands.Create(created.ErrorKnowledgeId, null, "ERROR", "gridfs.png", "image/png", new MemoryStream(png), ct, Guid.NewGuid());
    var mongoQueries = new EvidenceQueries(evidenceReads, new SqlTicketAccess(factory, requester), mongoStorage);
    await using (var realDownload = (await mongoQueries.Download(mongoImage.ImageEvidenceId, ct)).Content)
    {
        using var downloaded = new MemoryStream(); await realDownload.CopyToAsync(downloaded, ct);
        Check("Carga y descarga usan el GridFS existente con los mismos bytes", downloaded.ToArray().SequenceEqual(png));
    }
    await mongoCommands.Delete(mongoImage.ImageEvidenceId, ct);
    var uploadId = Guid.NewGuid();
    var duplicateFiles = await Task.WhenAll(
        Evidence(requester).Create(created.ErrorKnowledgeId, null, "ERROR", "retry.png", "image/png", new MemoryStream(png), ct, uploadId),
        Evidence(requester).Create(created.ErrorKnowledgeId, null, "ERROR", "retry.png", "image/png", new MemoryStream(png), ct, uploadId));
    Check("Reintento concurrente de archivo conserva una evidencia", duplicateFiles[0].ImageEvidenceId == duplicateFiles[1].ImageEvidenceId);
    await Throws<InvalidOperationException>("UploadId rechaza contenido diferente", () => Evidence(requester).Create(
        created.ErrorKnowledgeId, null, "ERROR", "different.png", "image/png", new MemoryStream(png), ct, uploadId));
    await Evidence(requester).Delete(duplicateFiles[0].ImageEvidenceId, ct);
    Check("Listar por ticket incluye reporte inicial", (await EvidenceQuery(requester).ListByTicket(created.CodeTicket, ct)).Count == 1);
    await Throws<ForbiddenException>("Otro solicitante no descarga evidencias", () => EvidenceQuery(otherRequester).Download(initial.ImageEvidenceId, ct));
    await using (var download = (await EvidenceQuery(requester).Download(initial.ImageEvidenceId, ct)).Content)
        Check("Descarga usa permisos de lectura del ticket", download.Length == png.Length);
    await Evidence(requester).Update(initial.ImageEvidenceId, new() { FileName = "report.png" }, ct);
    await Throws<EvidenceService.Domain.Exceptions.DomainException>("No se convierte reporte inicial en evidencia técnica",
        () => Evidence(requester).Update(initial.ImageEvidenceId, new() { AssociationType = "CAUSE" }, ct));
    await Evidence(requester).Delete(initial.ImageEvidenceId, ct);
    Check("Baja evidencia registra usuario y fecha", await sql.ExecuteScalarAsync<int>(
        "SELECT COUNT(*) FROM dbo.ImageEvidences WHERE ImageEvidenceId=@id AND DeletedByUserId=2 AND DeletedAt IS NOT NULL",
        new { id = initial.ImageEvidenceId }) == 1 && await evidenceReads.Get(initial.ImageEvidenceId, ct) is null);
    await Throws<EvidenceService.Domain.Exceptions.DomainException>("INITIAL_REPORT ya no es una asociación independiente", () => Evidence(requester).Create(
        null, created.CodeTicket, "INITIAL_REPORT", "x.png", "image/png", new MemoryStream(png), ct));

    var edited = await requesterTickets.Update(created.CodeTicket, new() { Title = "Incidente editado" }, ct);
    Check("Edición mantiene auditoría y filtra listados por propietario", edited.Title == "Incidente editado" && (await reads.List(5, ct)).Count == 0);
    var stale = (await tickets.GetByCodeAsync(created.CodeTicket, ct))!;
    var approved = await adminTickets.Approve(created.CodeTicket, ct);
    Check("Aprobación notifica al solicitante con actor y estado", mail.Attempts.Last().To == requesterEmail && mail.Attempts.Last().Subject.Contains("aprobada") && mail.Attempts.Last().Body.Contains("Danner") && mail.Attempts.Last().Body.Contains("En proceso"));
    Check("Aprobación se reconstruye desde historial", approved.Status == "EN_PROCESO" && approved.ReviewedByAdminId == 4 && approved.ReviewedAt.HasValue);
    stale.Update("Cambio obsoleto");
    await Throws<InvalidOperationException>("Escritura obsoleta no pisa una transición", () => tickets.UpdateAsync(stale, ct));
    await Throws<ForbiddenException>("Desarrollador sin asignación no crea conocimiento", () => Knowledge(otherDeveloper).Create(
        new() { CodeTicket = created.CodeTicket, TechnicalError = "Error" }, ct));
    var assigned = await developerTickets.Assign(created.CodeTicket, 3, ct);
    var afterAssign = mail.Attempts.Count;
    await developerTickets.Assign(created.CodeTicket, 3, ct);
    Check("Repetir la misma asignación no vuelve a enviar correos", mail.Attempts.Count == afterAssign);
    Check("Asignación usa historial y es idempotente", assigned.AssignedDeveloperId == 3 && assigned.AssignedAt.HasValue &&
        await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.TicketAssignments WHERE TicketId=@id", new { id }) == 1);
    var oldAssignment = (await tickets.GetByCodeAsync(created.CodeTicket, ct))!;
    await adminTickets.Assign(created.CodeTicket, 1, ct);
    Check("Reasignación notifica solo al nuevo responsable", mail.Attempts.Last().To == otherDeveloperEmail && mail.Attempts.Last().Subject.Contains("Asignación actualizada"));
    Check("Reasignación conserva la anterior y una sola activa", await sql.ExecuteScalarAsync<int>(
        "SELECT COUNT(*) FROM dbo.TicketAssignments WHERE TicketId=@id AND UnassignedAt IS NOT NULL", new { id }) == 1 &&
        (await reads.Get(created.CodeTicket, ct))?.AssignedDeveloperId == 1);
    oldAssignment.Resolve(3, true);
    await Throws<InvalidOperationException>("Asignación obsoleta no resuelve el ticket", () => tickets.UpdateAsync(oldAssignment, ct));
    await adminTickets.Assign(created.CodeTicket, 3, ct);
    await Throws<TicketWorkflowService.Domain.Exceptions.DomainException>("Resolver exige documentación completa", () => developerTickets.Resolve(created.CodeTicket, ct));

    var knowledge = (await knowledgeReads.Get(created.ErrorKnowledgeId, ct))!;
    Check("Insertar conocimiento respeta trigger y relación normalizada", (await knowledgeReads.Get(knowledge.ErrorKnowledgeId, ct))?.TechnicalError == "Reporte actualizado");
    await Knowledge(developer).Update(knowledge.ErrorKnowledgeId, new() { TechnicalError = "Error actualizado", RootCause = "Causa", ResolutionApplied = "Solución" }, ct);
    Check("Registrar causa y solución notifica al solicitante", mail.Attempts.TakeLast(2).All(message => message.To == requesterEmail) && mail.Attempts[^2].Subject.Contains("Diagnóstico") && mail.Attempts[^1].Subject.Contains("Solución registrada"));
    var afterDocumentation = mail.Attempts.Count;
    await Knowledge(developer).Update(knowledge.ErrorKnowledgeId, new() { RootCause = "Causa precisada" }, ct);
    Check("Corregir documentación ya registrada no duplica notificaciones", mail.Attempts.Count == afterDocumentation);
    Check("Desarrollador asignado puede completar documentación", await tickets.HasSolutionAsync(id, ct));
    await Throws<SqlException>("SQL conserva un conocimiento por ticket", () => Knowledge(developer).Create(
        new() { CodeTicket = created.CodeTicket, TechnicalError = "Duplicado" }, ct));
    await Throws<SqlException>("Historial de estado es inmutable", () => sql.ExecuteAsync(
        "UPDATE dbo.TicketStatusHistory SET Comment='x' WHERE TicketId=@id", new { id }));

    storage.OnUpload = async () => { await adminTickets.Assign(created.CodeTicket, 1, ct); };
    await Throws<ForbiddenException>("Reasignación durante carga vuelve a verificar el permiso", () => Evidence(developer).Create(
        knowledge.ErrorKnowledgeId, null, "CAUSE", "race.png", "image/png", new MemoryStream(png), ct));
    storage.OnUpload = null;
    await adminTickets.Assign(created.CodeTicket, 3, ct);
    var technical = await Evidence(developer).Create(knowledge.ErrorKnowledgeId, null, "ERROR", "error.png", "image/png", new MemoryStream(png), ct);
    var lostRepository = new LostCommitRepository(new EvidenceRepository(factory, developer));
    var recoveredCommand = new EvidenceCommands(lostRepository, storage, NullLogger<EvidenceCommands>.Instance, developer, new SqlTicketAccess(factory, developer));
    var beforeRecovery = storage.DeletedFiles;
    var recovered = await recoveredCommand.Create(knowledge.ErrorKnowledgeId, null, "ERROR", "committed.png", "image/png", new MemoryStream(png), ct, Guid.NewGuid());
    Check("Respuesta SQL perdida recupera el registro sin borrar su imagen", await evidenceReads.Get(recovered.ImageEvidenceId, ct) is not null && storage.DeletedFiles == beforeRecovery);
    await Evidence(developer).Delete(recovered.ImageEvidenceId, ct);
    var cause = await Evidence(developer).Create(knowledge.ErrorKnowledgeId, null, "CAUSE", "cause.png", "image/png", new MemoryStream(png), ct);
    var solution = await Evidence(developer).Create(knowledge.ErrorKnowledgeId, null, "RESOLUTION", "solution.png", "image/png", new MemoryStream(png), ct);
    Check("Las tres etapas tienen evidencias independientes", (await evidenceReads.Get(cause.ImageEvidenceId, ct))?.AssociationType == "CAUSE" &&
        (await evidenceReads.Get(solution.ImageEvidenceId, ct))?.AssociationType == "RESOLUTION");
    Check("Listar por conocimiento usa su asociación", (await EvidenceQuery(requester).List(knowledge.ErrorKnowledgeId, ct)).Count == 3);
    Check("Desarrollador no asignado puede leer evidencias", (await EvidenceQuery(otherDeveloper).Get(technical.ImageEvidenceId, ct)) is not null);
    await Throws<ForbiddenException>("Desarrollador no asignado no modifica evidencias", () => Evidence(otherDeveloper).Update(technical.ImageEvidenceId, new() { FileName = "x.png" }, ct));
    await Evidence(developer).Delete(technical.ImageEvidenceId, ct);
    await Throws<InvalidOperationException>("Conocimiento conserva referencias de evidencias eliminadas", () => Knowledge(developer).Delete(knowledge.ErrorKnowledgeId, ct));

    // Simulate a transition between authorization/upload and metadata INSERT.
    var compensatedBefore = storage.DeletedFiles;
    storage.OnUpload = async () => { await developerTickets.Resolve(created.CodeTicket, ct); };
    await Throws<InvalidOperationException>("Carga concurrente rechazada al resolver el ticket", () => Evidence(developer).Create(
        knowledge.ErrorKnowledgeId, null, "ERROR", "late.png", "image/png", new MemoryStream(png), ct));
    storage.OnUpload = null;
    Check("Falla SQL compensa el archivo cargado", storage.DeletedFiles == compensatedBefore + 1);
    await Throws<InvalidOperationException>("Documentación queda bloqueada al resolver", () => Knowledge(developer).Update(knowledge.ErrorKnowledgeId, new() { RootCause = "Cambio" }, ct));
    Check("Resolver notifica al solicitante y administración", mail.Attempts.TakeLast(2).Select(message => message.To).ToHashSet().SetEquals(new[] { requesterEmail, adminEmail }) && mail.Attempts.Last().Subject.Contains("Ticket solucionado"));
    var closed = await requesterTickets.AcceptSolution(created.CodeTicket, ct);
    Check("Cerrar notifica al desarrollador que atendió el incidente", mail.Attempts.Last().To == developerEmail && mail.Attempts.Last().Subject.Contains("ticket cerrado"));
    Check("Cierre obtiene actor/fecha de historial y cierra asignación", closed.Status == "CERRADO" && closed.ClosedByUserId == 2 &&
        closed.ClosedAt.HasValue && closed.AssignedDeveloperId is null && (await reads.Get(created.CodeTicket, ct)) == closed);

    var rejected = await requesterTickets.Create(new() { Title = "Rechazo", TechnicalError = "Detalle" }, ct);
    var rejection = await adminTickets.Reject(rejected.CodeTicket, "Motivo", ct);
    Check("Motivo de rechazo se proyecta desde historial", rejection.RejectionReason == "Motivo" && (await reads.Get(rejected.CodeTicket, ct)) == rejection);

    var deleted = await requesterTickets.Create(new() { Title = "Baja", TechnicalError = "Detalle" }, ct);
    await requesterTickets.Delete(deleted.CodeTicket, ct);
    Check("Baja administrativa no cambia estado ni duplica historial", await sql.ExecuteScalarAsync<int>("""
        SELECT COUNT(*) FROM dbo.Tickets t WHERE CodeTicket=@code AND DeletedByUserId=2 AND DeletedAt IS NOT NULL
        AND CurrentStatusId=1 AND (SELECT COUNT(*) FROM dbo.TicketStatusHistory h WHERE h.TicketId=t.TicketId)=1
        """, new { code = deleted.CodeTicket }) == 1);
    Check("Tickets eliminados no aparecen en consultas", await tickets.GetByCodeAsync(deleted.CodeTicket, ct) is null && await reads.Get(deleted.CodeTicket, ct) is null);

    var second = await requesterTickets.Create(new() { Title = "Otro", TechnicalError = "Detalle" }, ct);
    var secondId = (await tickets.GetByCodeAsync(second.CodeTicket, ct))!.TicketId;
    await Throws<SqlException>("TicketId es inmutable en conocimiento", () => sql.ExecuteAsync(
        "UPDATE dbo.ErrorKnowledge SET TicketId=@secondId WHERE ErrorKnowledgeId=@knowledgeId", new { secondId, knowledgeId = knowledge.ErrorKnowledgeId }));
    await Throws<SqlException>("TicketId es inmutable en evidencias", () => sql.ExecuteAsync(
        "UPDATE dbo.ImageEvidences SET TicketId=@secondId WHERE ImageEvidenceId=@evidenceId", new { secondId, evidenceId = initial.ImageEvidenceId }));

    var failedMailTicket = await requesterTickets.Create(new() { Title = "Fallo de correo", TechnicalError = "Reporte" }, ct);
    mail.FailFor = requesterEmail;
    var reason = "Falta contexto <pendiente> & detalle";
    var failedMailRejection = await adminTickets.Reject(failedMailTicket.CodeTicket, reason, ct);
    Check("Falla de SMTP no revierte el rechazo", failedMailRejection.Status == "RECHAZADO" && (await reads.Get(failedMailTicket.CodeTicket, ct))?.Status == "RECHAZADO" && mail.Failed > 0);
    Check("Correo de rechazo incluye motivo y enlace real con HTML escapado", mail.Attempts.Last().To == requesterEmail && mail.Attempts.Last().Body.Contains("Falta contexto &lt;pendiente&gt; &amp; detalle") && !mail.Attempts.Last().Body.Contains("<pendiente>") && mail.Attempts.Last().Body.Contains("http://localhost:4200/tickets/" + failedMailTicket.CodeTicket));
    var failedAttempts = mail.Attempts.Count;
    await Throws<TicketWorkflowService.Domain.Exceptions.DomainException>("Reintentar rechazo ya realizado no vuelve a notificar", () => adminTickets.Reject(failedMailTicket.CodeTicket, reason, ct));
    Check("No hay un segundo envío por repetir la transición", mail.Attempts.Count == failedAttempts);
    mail.FailFor = null;
    Check("Los envíos se ejecutan después de confirmar SQL", emailsAfterCommit);
    var noLink = TicketEmailTemplate.Render(TicketNotification.From(failedMailRejection, TicketNotificationKind.Rejected, 4),
        new TicketEmailRecipient { RecipientUserId = 2, RecipientName = "Carlos" }, "Psep", null);
    Check("Sin URL configurada no se inventa un enlace", !noLink.Html.Contains("href="));
    Check("No quedan campos innecesarios de creación en el esquema", await sql.ExecuteScalarAsync<int>(
        "SELECT COUNT(*) FROM sys.columns WHERE object_id=OBJECT_ID('dbo.Tickets') AND name LIKE 'CreationRequest%'") == 0);

    Console.WriteLine($"{count} checks passed against an isolated SQL Server database.");
}
finally
{
    try { if (mongoUsed) await mongoClient.DropDatabaseAsync(database, ct); }
    finally
    {
        SqlConnection.ClearAllPools();
        await master.ExecuteAsync($"ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]");
    }

}

void Check(string name, bool condition)
{
    if (!condition) throw new InvalidOperationException(name);
    Console.WriteLine("PASS: " + name);
    count++;
}

async Task Throws<T>(string name, Func<Task> operation) where T : Exception
{
    try { await operation(); }
    catch (T) { Check(name, true); return; }
    throw new InvalidOperationException("Expected " + typeof(T).Name + ": " + name);
}

sealed record TestUser(int Id, string Role) : ICurrentUser;
sealed class TestConnectionFactory(string connectionString) : ISqlConnectionFactory
{
    public IDbConnection CreateConnection() => new SqlConnection(connectionString);
}

sealed class TestImageStorage : IImageStorage
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> files = new();
    public Func<Task>? OnUpload { get; set; }
    public int DeletedFiles { get; private set; }
    public async Task<string> UploadAsync(string fileName, string mimeType, Stream content, CancellationToken ct)
    {
        var id = Guid.NewGuid().ToString("N")[..24];
        using var data = new MemoryStream();
        await content.CopyToAsync(data, ct);
        files[id] = data.ToArray();
        if (OnUpload is not null) await OnUpload();
        return id;
    }
    public Task<Stream> OpenReadAsync(string fileId, CancellationToken ct) => Task.FromResult<Stream>(new MemoryStream(files[fileId]));
    public Task DeleteAsync(string fileId, CancellationToken ct)
    {
        files.TryRemove(fileId, out _);
        DeletedFiles++;
        return Task.CompletedTask;
    }
}

sealed class LostCommitRepository(EvidenceService.Domain.Repositories.IEvidenceRepository inner) : EvidenceService.Domain.Repositories.IEvidenceRepository
{
    public Task<long?> GetTicketIdAsync(Guid? id, string? code, CancellationToken ct = default) => inner.GetTicketIdAsync(id, code, ct);
    public Task<EvidenceService.Domain.Entities.Evidence?> GetByIdAsync(Guid id, CancellationToken ct = default) => inner.GetByIdAsync(id, ct);
    public Task<EvidenceService.Domain.Entities.Evidence?> GetUploadAsync(Guid id, CancellationToken ct = default) => inner.GetUploadAsync(id, ct);
    public async Task<EvidenceService.Domain.Entities.Evidence> AddAsync(EvidenceService.Domain.Entities.Evidence evidence, CancellationToken ct = default)
    {
        await inner.AddAsync(evidence, ct);
        throw new IOException("Lost commit acknowledgement");
    }
    public Task UpdateAsync(EvidenceService.Domain.Entities.Evidence evidence, CancellationToken ct = default) => inner.UpdateAsync(evidence, ct);
    public Task DeleteAsync(EvidenceService.Domain.Entities.Evidence evidence, CancellationToken ct = default) => inner.DeleteAsync(evidence, ct);
}

sealed record CheckEmail(string To, string Subject, string Body);
sealed class CheckEmailService : IEmailService
{
    public List<CheckEmail> Attempts { get; } = [];
    public string? FailFor { get; set; }
    public int Failed { get; private set; }
    public Func<CheckEmail, Task>? BeforeSend { get; set; }
    public async Task SendEmailAsync(string to, string subject, string body)
    {
        var message = new CheckEmail(to, subject, body);
        Attempts.Add(message);
        if (BeforeSend is not null) await BeforeSend(message);
        if (to == FailFor) { Failed++; throw new IOException("Simulated SMTP failure"); }
    }
}
