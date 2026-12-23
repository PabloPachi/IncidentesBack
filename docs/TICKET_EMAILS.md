# Correos del ciclo de tickets

Los casos de uso llaman al notificador después de guardar la operación principal. Se reutiliza `IEmailService` / `MailKitEmailService`; el servicio SMTP existente conserva su implementación y credenciales. No se crean tablas, colas ni procesos de envío en segundo plano.

| Acción confirmada | Destinatarios |
|---|---|
| Crear incidente | Administradores |
| Aprobar | Solicitante |
| Rechazar | Solicitante, con el motivo completo |
| Primera asignación | Responsable y solicitante; administradores si el desarrollador toma el incidente |
| Reasignar | Nuevo responsable |
| Primera causa raíz | Solicitante |
| Primera solución documentada | Solicitante |
| Marcar resuelto | Solicitante y administradores |
| Aceptar solución y cerrar | Desarrollador que atendió el incidente |
| Dar de baja una solicitud | Administradores |

Las copias a administración excluyen al administrador que realizó la acción. Las direcciones se consultan en el mismo `IUserService` que utiliza identidad; no se mantienen listas adicionales de correos. Se elimina cualquier repetición de dirección dentro de un envío. Las correcciones de título, error técnico o documentación ya registrada no generan correos adicionales. Asignar otra vez al mismo responsable tampoco notifica.

El flujo actual no tiene una operación para solicitar información adicional. `/start-progress` es un alias de aprobación, por lo que produce la misma notificación, sin otro envío de inicio.

Una plantilla común en español incluye el incidente, título, actor, estado al confirmar la acción y siguiente paso. El rechazo siempre incluye el motivo, con contenido escapado para HTML. El enlace usa la ruta real `/tickets/{codeTicket}` y `TicketEmails:FrontendBaseUrl`; si no se configura una URL, se omite el enlace.

## Configuración existente

TicketWorkflow sigue utilizando su sección `EmailSettings` de siempre. ErrorKnowledge reutiliza ese mismo archivo en la estructura de desarrollo del repositorio. Si las APIs se publican en directorios diferentes, indicar `TicketEmails__SettingsFile` con la ruta al archivo de configuración existente de TicketWorkflow. También se admiten las mismas variables `EmailSettings__...` de entorno para ambos procesos. No copiar las credenciales a otro archivo.

El envío es directo. Si SMTP falla, se registra el error y se conserva el resultado de negocio; se continúa con los demás destinatarios. No hay reintentos persistentes ni garantía de recuperación tras cerrar el proceso. No se repiten automáticamente envíos cuyo resultado SMTP sea incierto.

## Verificación

`tests/NormalizedSchema.Checks` ejercita los casos de uso contra SQL Server y captura los correos con una implementación de prueba de `IEmailService`. Verifica destinatarios, motivo de rechazo, enlaces, escape de HTML, envíos después de COMMIT, ausencia de correos en operaciones fallidas y conservación del rechazo cuando se simula una falla SMTP. Estas pruebas no envían mensajes a usuarios reales.
