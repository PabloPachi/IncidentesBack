# Psep — seguimiento de errores en producción

Backend para reportar incidentes de producción, asignarlos a desarrolladores, documentar su causa y solución, y adjuntar capturas como evidencia. Son cuatro APIs en .NET 10 con SQL Server (incidentes, auditoría y metadatos) y MongoDB GridFS (imágenes).

| Servicio | Responsabilidad | URL local |
|---|---|---|
| Identity | Login, sesión y menús por rol | http://localhost:5130 |
| TicketWorkflow | Incidentes, estados y asignaciones | http://localhost:5272 |
| ErrorKnowledge | Causa raíz y solución | http://localhost:5278 |
| Evidence | Imágenes de evidencia | http://localhost:5214 |

## Requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0)
- SQL Server en `localhost`, con autenticación de Windows, y la herramienta `sqlcmd`
- MongoDB en `localhost:27017`

Si tus servidores usan otra dirección o credenciales, consulta [Configuración](#configuración).

## Puesta en marcha

Ejecuta los comandos en PowerShell desde la raíz del repositorio.

### 1. Crear la base de datos

```powershell
sqlcmd -S localhost -E -C -I -b -f 65001 -i Database\CreateDatabase.sql
```

El script crea la base `Psep` con sus tablas, catálogos, triggers y procedimientos. Si `Psep` ya tiene tablas, avisa y no modifica nada. `-f 65001` conserva las tildes. MongoDB no requiere preparación: la base se crea al subir la primera imagen.

### 2. Compilar

```powershell
dotnet build ProductionErrorSystem.slnx -m:1
```

### 3. Levantar las cuatro APIs

Cada una en su propia terminal:

```powershell
dotnet run --project src/Services/Identity/IdentityService.API
dotnet run --project src/Services/TicketWorkflow/TicketWorkflowService.API
dotnet run --project src/Services/ErrorKnowledge/ErrorKnowledgeService.API
dotnet run --project src/Services/Evidence/EvidenceService.API
```

O todas a la vez, cada una en una ventana nueva:

```powershell
"Identity", "TicketWorkflow", "ErrorKnowledge", "Evidence" | ForEach-Object {
    Start-Process dotnet "run --no-build --project src/Services/$_/${_}Service.API"
}
```

Para detenerlas, pulsa `Ctrl+C` en cada ventana.

### 4. Comprobar que funciona

```powershell
$body = [Text.Encoding]::UTF8.GetBytes('{"email":"psep.juan@gmail.com","password":"contraseña"}')
Invoke-RestMethod http://localhost:5130/api/auth/login -Method Post -ContentType "application/json" -Body $body -SessionVariable sesion | Format-List

$ticket = '{"title":"Prueba","technicalError":"Error de prueba"}'
Invoke-RestMethod http://localhost:5272/api/tickets -Method Post -ContentType "application/json" -Body $ticket -WebSession $sesion | Format-List
Invoke-RestMethod http://localhost:5272/api/tickets -WebSession $sesion | Format-List
```

El último comando debe listar el incidente recién creado.

OpenAPI está en `/openapi/v1.json` de cada API, solo en Development. Identity lo sirve sin sesión; las otras tres requieren haber iniciado sesión. CORS admite el frontend en `http://localhost:4200`.

## Problemas frecuentes

| Síntoma | Solución |
|---|---|
| `sqlcmd` no se conecta a `localhost` | Comprueba que el servicio de SQL Server esté iniciado. Con SQL Server Express, usa `-S localhost\SQLEXPRESS` y define la conexión como se indica debajo de la tabla |
| `sqlcmd` no se reconoce | Instálalo con `winget install sqlcmd`, o abre `Database\CreateDatabase.sql` en SQL Server Management Studio y ejecútalo |
| `Unable to load DLL 'Microsoft.Data.SqlClient.SNI.dll'… filename or extension is too long` | La ruta de la carpeta es demasiado larga para Windows. Clona el repositorio en una ruta corta, como `C:\psep` |
| `Failed to bind to address` | Otra aplicación usa ese puerto, o la API ya está en ejecución. Ciérrala y vuelve a intentarlo |
| Falla la subida de imágenes | Comprueba que MongoDB esté iniciado en `localhost:27017` |
| Avisos `NU1902` o `NU1903` al compilar | Son advertencias de dependencias; no impiden compilar ni ejecutar |
| Aviso `Failed to determine the https port for redirect` | Es normal al ejecutar en local por HTTP |

Con SQL Server Express, ejecuta esto en cada terminal antes de levantar las APIs:

```powershell
$env:ConnectionStrings__DefaultConnection = "Server=localhost\SQLEXPRESS;Database=Psep;Trusted_Connection=True;TrustServerCertificate=True;"
```

## Configuración

Los valores no secretos están en el `appsettings.json` de cada API. Los secretos se dejan vacíos y se definen con variables de entorno, que tienen prioridad sobre los archivos. **No guardes claves reales en el repositorio.**

| Variable | APIs | Valor por defecto |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | TicketWorkflow, ErrorKnowledge, Evidence | `Psep` en `localhost`, autenticación de Windows |
| `MongoDb__ConnectionString` | Evidence | `mongodb://localhost:27017` |
| `MongoDb__DatabaseName` | Evidence | `PsepEvidence` |
| `Jwt__Key` | Las cuatro, con el mismo valor | Clave pública de desarrollo; vacía fuera de Development |
| `Jwt__Issuer`, `Jwt__Audience` | Las cuatro, con el mismo valor | `psep.identity`, `psep.services` |
| `EmailSettings__SenderEmail`, `EmailSettings__AppPassword` | TicketWorkflow, ErrorKnowledge | Vacías: no se envían correos |
| `TicketEmails__FrontendBaseUrl` | TicketWorkflow, ErrorKnowledge | `http://localhost:4200` |

Define las variables antes de `dotnet run`, en la misma terminal. Por ejemplo, para SQL Server con usuario y contraseña:

```powershell
$env:ConnectionStrings__DefaultConnection = "Server=localhost,1433;Database=Psep;User Id=sa;Password=<tu-contraseña>;TrustServerCertificate=True;"
```

**Clave JWT.** `appsettings.Development.json` incluye una clave pública, válida solo para desarrollo local. En cualquier otro entorno genera una propia (mínimo 32 caracteres) y usa la misma en las cuatro APIs:

```powershell
$bytes = New-Object byte[] 48
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
$env:Jwt__Key = [Convert]::ToBase64String($bytes)
```

**Correo.** Es opcional. Sin configurarlo, el sistema funciona y solo registra el fallo de envío. Para Gmail, usa una [contraseña de aplicación](https://myaccount.google.com/apppasswords). Más detalles en [docs/TICKET_EMAILS.md](docs/TICKET_EMAILS.md).

### Actualizar una base existente

Haz un respaldo primero. Si la base ya tiene el esquema normalizado, aplica en orden los scripts pendientes desde `0002`. `0003` migra la descripción al reporte técnico y enlaza sus evidencias, sin modificar GridFS. Para esquemas anteriores al normalizado no se incluye migración.

## Usuarios de demostración y sesión

No hay registro de usuarios: `IdentityRepository` simula un proveedor externo. **Sustitúyelo antes de exponer el sistema a usuarios reales**; el puerto `IUserService` permite hacerlo sin cambiar los casos de uso.

Todos usan la contraseña `contraseña`:

| UserId | Correo | Rol | Menús |
|---|---|---|---|
| 1 | `psep.ramiro@gmail.com` | DESARROLLADOR | `incidentes`, `asignaciones`, `causas` |
| 2 | `psep.carlos@gmail.com` | SOLICITANTE | `mis-incidentes` |
| 3 | `psep.brandon@gmail.com` | DESARROLLADOR | `incidentes`, `asignaciones`, `causas` |
| 4 | `psep.danner@gmail.com` | ADMIN | `incidentes`, `asignaciones`, `revisiones`, `causas` |
| 5 | `psep.juan@gmail.com` | SOLICITANTE | `mis-incidentes` |

Son direcciones de ejemplo. Antes de configurar el correo, cámbialas en [IdentityRepository.cs](src/Services/Identity/IdentityService.Infrastructure/Persistence/Repositorie/IdentityRepository.cs) por cuentas tuyas: las notificaciones se envían a ellas.

| Ruta de Identity | Uso |
|---|---|
| `POST /api/auth/login` | Recibe `email` y `password`; devuelve `id`, `email`, `role` y `menu` |
| `GET /api/auth/check-session` | Devuelve la sesión actual |
| `POST /api/auth/logout` | Cierra la sesión |

El login entrega el JWT en la cookie HttpOnly `X-Access-Token`, no en el cuerpo de la respuesta. Las demás APIs aceptan esa cookie o `Authorization: Bearer <token>`. El token incluye `sub`, `email`, `rol`, `menu` y `usuario`.

`menu` solo controla la navegación; cada API verifica roles y propiedad por su cuenta. El catálogo se describe en [src/Services/Identity/README.md](src/Services/Identity/README.md).

## Estructura

```text
Database/             CreateDatabase.sql (base nueva) y 0001-0005 (actualizaciones)
docs/                 Ciclo de vida de los incidentes y correos
src/BuildingBlocks/   Código compartido: Contracts, Persistence, SharedKernel
src/Services/         Un directorio por servicio: API, Application, Domain, Infrastructure
testApiJS/            Scripts de prueba manual en Node.js
tests/                Verificaciones ejecutables
```

## Ciclo de vida y evidencias

La descripción inicial se guarda exclusivamente en `ErrorKnowledge.TechnicalError`. Crear un ticket con `title`, `technicalError` crea el incidente, su historial y el primer reporte técnico en una sola transacción. La respuesta devuelve `errorKnowledgeId`; el frontend lo utiliza directamente para adjuntar imágenes, sin crear otro conocimiento.

| Etapa | Texto | Evidencia | Permiso |
|---|---|---|---|
| Reporte inicial | TechnicalError | ERROR | Propietario o admin en SOLICITUD |
| Causa raíz | RootCause | CAUSE | Desarrollador asignado o admin en EN_PROCESO |
| Solución | ResolutionApplied | RESOLUTION | Desarrollador asignado o admin en EN_PROCESO |

Las tres etapas usan `POST /api/evidence` con KnowledgeId, AssociationType, UploadId y File. Se mantienen validación de imágenes, GridFS, metadatos SQL y compensación de archivos existentes. Cada archivo conserva UploadId para reintentar sin duplicados; la pantalla indica qué se confirmó y conserva los pendientes. Las asociaciones de ticket, conocimiento y etapa son inmutables. SOLUCION se admite como alias de entrada; las respuestas usan RESOLUTION. INITIAL_REPORT ya no es una asociación separada.

Las revisiones, asignaciones y cierre conservan el flujo SOLICITUD → EN_PROCESO → RESUELTO → CERRADO, con rechazo por admin. Resolver requiere asignación y documentación completa. Las transiciones/asignaciones/bajas usan los procedimientos SQL existentes. DELETE mantiene la baja administrativa con DeletedAt/DeletedByUserId, sin cambiar el estado. Revisión/cierre se proyectan desde TicketStatusHistory y asignación desde TicketAssignments.

Los solicitantes leen únicamente sus incidentes; desarrolladores y admin pueden consultar todos. Las escrituras vuelven a comprobar permisos bajo el bloqueo del ticket para impedir que una reasignación o transición concurrente habilite una operación obsoleta. Después de resolver, la documentación queda disponible para lectura y descarga.

Consulta contratos, recuperación, migración y pruebas en [docs/TICKET_LIFECYCLE.md](docs/TICKET_LIFECYCLE.md).

## CQRS, DDD y dependencias

CQRS aquí separa el camino de escritura del de lectura, sin añadir un bus de mensajes ni duplicar el modelo de datos:

- **TicketWorkflow**: `TicketCommands` carga el agregado `Ticket`, ejecuta sus reglas y lo guarda con historial; `TicketQueries` consulta `ITicketReadStore`, que proyecta directamente a `TicketDto` desde SQL. Los listados ya no crean agregados completos.
- **ErrorKnowledge**: `KnowledgeCommands` modifica `ErrorKnowledge` y aplica permisos; `KnowledgeQueries` consulta `IKnowledgeReadStore` para responder DTOs directamente.
- **Evidence**: `EvidenceCommands` coordina el agregado, GridFS y SQL; `EvidenceQueries` proyecta DTOs desde SQL y abre los bytes solo para preview/descarga.
- **Identity**: el login es una operación de escritura de sesión en `LoginCommandHandler`; no hay una consulta persistida porque la identidad de demostración se resuelve en el adaptador externo simulado.

Los controladores llaman a estos casos de uso directamente. Los DTO de entrada son los datos del comando; no se crean records `XCommand` que solo envuelven el mismo DTO, ni handlers de una línea por endpoint. Las lecturas y escrituras tienen contratos de persistencia separados donde existe una necesidad concreta. No se comparte DTO de API con el agregado para persistirlo.

Los agregados protegen transiciones e invariantes; Application coordina permisos, repositorios y servicios; Infrastructure implementa Dapper y GridFS. Factory, Repository y Adapter se conservan por sus responsabilidades concretas. No se añaden interfaces por cada método, un mediador, un bus, eventos distribuidos ni un segundo almacén de lectura: el SQL Server compartido es suficiente para este tamaño de sistema.

## Arquitectura

- **Domain**: entidades encapsuladas, invariantes y transiciones. Sin HTTP, Dapper, MongoDB ni atributos de serialización de perfiles externos.
- **Application**: casos de uso, DTO y permisos. `ICurrentUser` y `ITicketAccess` son puertos; no dependen de HttpContext ni SQL. Sin mediador ni repositorios genéricos.
- **Infrastructure**: adaptadores Dapper, GridFS e identidad simulada. Traduce estado/columnas al esquema de 0001. `SqlTicketAccess` es un adaptador de consulta compartido para verificar acceso al incidente desde conocimiento/evidencias; estas APIs comparten la base SQL actual.
- **API**: controladores, multipart, lectura de claims y errores HTTP (401 autenticación, 403 permisos, 404 inexistente, 409 reglas/conflictos).

Los casos de uso se registran directamente en DI. Factory para conexiones, Repository para agregados y Adapter para identidad/archivos resuelven necesidades concretas. No se añadieron buses, abstracciones genéricas ni sincronización de usuarios locales.

## Verificación del esquema normalizado

```powershell
dotnet run --project tests/NormalizedSchema.Checks
dotnet run --project tests/IdentityService.MenuChecks
```

La primera verificación crea y elimina una base `Psep_Checks_<guid>` en SQL Server local, sin tocar Psep. Requiere permisos para crear bases y `nested triggers` habilitado. Para otro servidor, configurar `PSEP_TEST_SQL` con una cadena de conexión de pruebas. Prueba repositorios y casos de uso contra los scripts reales, permisos, concurrencia, historial, bajas auditadas y compensación de archivos; utiliza un almacén en memoria para simular fallos y una base MongoDB temporal para comprobar GridFS real. MongoDB debe estar disponible; admite PSEP_TEST_MONGO.

## Correos de tickets

Los casos de uso envían los correos mediante `IEmailService` después de guardar; los errores SMTP se registran sin revertir la operación. No se agregan tablas ni colas de correo. Destinatarios, configuración compartida y pruebas: [docs/TICKET_EMAILS.md](docs/TICKET_EMAILS.md).
