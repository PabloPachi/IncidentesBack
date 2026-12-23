# Menús de Identity

`IdentityService.Infrastructure/Persistence/Repositorie/UserMenu.json` es la fuente
de los menús. Su estructura es: arreglo de grupos, arreglos de
entradas y campos `menu_id`, `menu`, `descripcion`, `dependencia`, `rol_id`, `rol`.

El rol actual del usuario selecciona el grupo externo: `DESARROLLADOR` usa
`desarrollador`, `SOLICITANTE` usa `solicitante` y `ADMIN` usa `admin`. Los campos
`rol` y `rol_id` de las entradas son metadatos del catálogo y no cambian el rol del usuario.
Los IDs repetidos no eliminan entradas con nombres distintos.

La respuesta de login y check-session conserva `id`, `email`, `role` y
`menu: string[]`. El adaptador de infraestructura traduce los nombres:

| Nombre del archivo | Clave del frontend |
| --- | --- |
| TODOS LOS INCIDENTES | incidentes |
| MIS INCIDENTES | mis-incidentes |
| ASIGNACIONES | asignaciones |
| CAUSAS Y SOLUCIONES | causas |
| REVISIONES | revisiones |

Solo se devuelven entradas del grupo correspondiente en el JSON. Por ejemplo,
el catálogo actual de solicitante produce `["mis-incidentes"]`. No se agregan
menús como `dashboard` o `registrar-incidente` por código.
Los menús organizan la interfaz; la autorización de operaciones sigue en los servicios.

En el catálogo local, las entradas de administrador usan `ADMIN` y `rol_id: 369`.
`REVISIONES` tiene `menu_id: 3113` y `CAUSAS Y SOLUCIONES` conserva `3115`.
El solicitante utiliza `MIS INCIDENTES` con `menu_id: 3117`. Estos valores mantienen
identidades distintas para menús diferentes y roles consistentes dentro de cada grupo.

El catálogo se carga una vez y se valida al arrancar Identity. Si falta el archivo,
hay un formato inválido o un nombre sin traducción configurada, el arranque falla
con un mensaje de configuración; no se conceden menús alternativos. Para agregar
un nombre nuevo se define también su traducción al contrato de navegación.
El archivo se copia automáticamente a la salida de compilación y de publicación.
Después de actualizarlo, recompilar/publicar y reiniciar Identity para cargarlo.
`check-session` consulta el catálogo cargado en lugar de devolver menús antiguos
de la cookie. El frontend obtiene la lista actual en su siguiente verificación de sesión.

Comprobaciones del lector, contrato de sesión y casos de configuración inválida:

```powershell
dotnet run --project tests/IdentityService.MenuChecks
```
