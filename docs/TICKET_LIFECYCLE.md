# Reporte inicial, causa y solución

El incidente se identifica por `Tickets.CodeTicket` y `Title`. Su contenido inicial es `ErrorKnowledge.TechnicalError`: no existe una descripción independiente en Tickets. Se mantiene un solo ErrorKnowledge por ticket, con tres campos y evidencias separadas por etapa.

Las causas corregidas fueron: la creación separada de ticket y conocimiento; el permiso del solicitante limitado a INITIAL_REPORT sin KnowledgeId; la discrepancia entre RESOLUTION en el frontend y los catálogos/validaciones del backend; y la recuperación incompleta de archivos pendientes. No bastaba con ampliar la expresión regular: también se corrigieron relaciones, reglas SQL, permisos y recuperación de la pantalla.

| Etapa | Texto en ErrorKnowledge | AssociationType | Quién escribe |
|---|---|---|---|
| Reporte inicial | TechnicalError | ERROR | Solicitante propietario o admin en SOLICITUD; desarrollador asignado o admin en EN_PROCESO |
| Diagnóstico | RootCause | CAUSE | Desarrollador asignado o admin en EN_PROCESO |
| Solución | ResolutionApplied | RESOLUTION | Desarrollador asignado o admin en EN_PROCESO |

La solución requiere una causa documentada. Las imágenes requieren el texto de su etapa. Después de resolver, la documentación queda disponible para consulta y descarga. Los permisos se vuelven a comprobar dentro de la transacción, bloqueando el mismo ticket que las asignaciones y transiciones.

## Crear el incidente

`POST /api/tickets`, solicitante o administrador:

```json
{
  "title": "No puedo confirmar un pago",
  "technicalError": "Al confirmar aparece un error y el pago no finaliza."
}
```

La misma transacción crea Tickets, su historial inicial y ErrorKnowledge. Si falla el reporte, se revierte la creación completa. La respuesta contiene `codeTicket`, `technicalError` y `errorKnowledgeId`, además del estado y auditoría del ticket. Cada POST crea un incidente; si se pierde la respuesta, consultar el listado antes de repetir la creación.

No se debe realizar un segundo POST a knowledge después de crear un ticket. Su reporte ya existe. El solicitante puede corregir `technicalError` mediante `PUT /api/knowledge/{id}` mientras su incidente esté en SOLICITUD; no puede escribir causa ni solución.

## Documentar causa y solución

Consultar `GET /api/knowledge?codeTicket=...` y actualizar su registro con `PUT /api/knowledge/{errorKnowledgeId}`:

```json
{ "rootCause": "La conexión con el proveedor expiraba." }
```

```json
{ "resolutionApplied": "Se corrigió el tiempo de espera y se verificó el pago." }
```

La asociación entre ticket y conocimiento es inmutable. El reporte técnico inicial no se elimina por separado del incidente. No hay un endpoint nuevo de almacenamiento ni otro servicio de imágenes.

## Adjuntar imágenes en las tres etapas

Usar siempre `POST /api/evidence`, multipart:

| Campo | Valor |
|---|---|
| KnowledgeId | El errorKnowledgeId del ticket, obligatorio |
| AssociationType | ERROR, CAUSE o RESOLUTION |
| UploadId | UUID generado una vez por archivo y conservado al reintentar |
| File | PNG, JPEG, GIF o WebP, máximo 10 MiB |
| CodeTicket | Opcional; si se envía debe corresponder al conocimiento |

`SOLUCION` se admite como alias de entrada de `RESOLUTION`; las respuestas y el catálogo usan `RESOLUTION`. `INITIAL_REPORT` ya no crea evidencias separadas del conocimiento.

El mecanismo existente sigue comprobando tamaño, MIME, firma y nombre de archivo, y guardando bytes en MongoDB GridFS y metadatos en SQL Server. Todas las evidencias incluyen TicketId y ErrorKnowledgeId; el tipo corresponde únicamente a su etapa y no puede cambiarse al editar metadatos. Se puede editar el nombre del archivo.

El mismo UploadId y contenido devuelven la misma evidencia. Reutilizarlo para otro archivo, etapa, conocimiento o usuario se rechaza con 409. La baja de una evidencia no permite recrearla reutilizando su identificador.

`GET /api/evidence?knowledgeId=...` recupera las tres etapas; el frontend las separa por AssociationType. Preview y descarga mantienen el mecanismo autenticado existente.

## Guardados independientes y recuperación

El texto y las imágenes son operaciones independientes porque SQL y GridFS no comparten una transacción distribuida. Guardar texto sin imágenes es válido: los adjuntos son opcionales. El frontend confirma los pasos completados y conserva cada archivo fallido con su UploadId; al reintentar envía únicamente los pendientes. No vuelve a crear ticket ni conocimiento. Las colas se conservan durante la sesión de la aplicación; recargar o cerrar el navegador descarta archivos locales todavía no confirmados.

Si SQL rechaza una evidencia después de cargarla, se elimina el archivo nuevo mediante la compensación existente. Si se pierde la respuesta de COMMIT, primero se consulta UploadId para recuperar el resultado y conservar una imagen ya referenciada. Si SQL también está inaccesible durante esa comprobación, se conserva el archivo y se registra UploadId/GridFsFileId para reconciliación; borrarlo sin conocer el resultado podría destruir una evidencia válida. Sigue sin haber una garantía de atomicidad distribuida durante una caída simultánea de servicios.

## Migración y comprobaciones

En una base normalizada existente, respaldar y aplicar `Database/0002_FixImmutableTicketTriggers.sql` y después `Database/0003_TicketReportsAndEvidenceLifecycle.sql`, antes de iniciar este backend y frontend. 0003 migra Description a TechnicalError, conserva ambos textos cuando difieren, enlaza adjuntos INITIAL_REPORT al conocimiento del mismo ticket y normaliza SOLUCION a RESOLUTION. Usa los códigos del catálogo para conservar correctamente sus IDs y archivos. No modifica GridFS. Es repetible.

En bases nuevas, ejecutar únicamente `Database/CreateDatabase.sql`.

`0002` solo corrige la detección de cambios de TicketId y conserva las reglas instaladas por las migraciones posteriores. Reaplicarlo después de `0003` no debe volver a bloquear el reporte inicial en SOLICITUD; esta secuencia está cubierta por una prueba de regresión.

```powershell
dotnet build ProductionErrorSystem.slnx -m:1
dotnet run --project tests/NormalizedSchema.Checks
```

Las comprobaciones usan bases SQL y MongoDB temporales `Psep_Checks_<guid>` y las eliminan al finalizar. Configuración opcional: `PSEP_TEST_SQL`, `PSEP_TEST_MONGO`. Verifican migración con datos previos, creación atómica, permisos, evidencias de cada etapa, GridFS real, reintentos, concurrencia y compensación. No aplican migraciones a Psep.

En `psep-frontend`:

```powershell
npm run build
npm test -- --watch=false --include="src/app/features/tickets/**/*.spec.ts" --include="src/app/core/api/backend-contract.spec.ts" --include="src/app/core/feedback/operation-feedback.spec.ts"
```
