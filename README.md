# Mesa de Ayuda - Proyecto final

Aplicación web de mesa de ayuda hecha con **Blazor (Interactive Server)**, **.NET 10** y **MySQL**, con acceso a datos mediante
**ADO.NET** (paquete `MySqlConnector`). Integra y amplía los hitos anteriores: gestión de tickets, mantenimiento de categorías y
técnicos, asignación de responsables, comentarios de atención, historial de cambios de estado con cierre y reapertura, y dos reportes
con salida a PDF. Todo se guarda en la base de datos y se conserva al reiniciar la aplicación.

## Requisitos
- .NET 10 SDK
- MySQL 8.0.16 o superior (local o alojado). Se necesita 8.0.16+ porque la base usa restricciones `CHECK`.
- Cliente `mysql`, MySQL Workbench o HeidiSQL para ejecutar el script

## Creación de la base de datos
El script está en `Database/mesa_ayuda.sql`. **Elimina y vuelve a crear la base `mesa_ayuda`**, crea las tablas y carga datos ficticios
de muestra (6 técnicos, 5 categorías, 3 estados, 48 tickets con su historial y comentarios). Úselo solo para preparar o reiniciar la base de
demostración.

> **Codificación de caracteres:** cargue el script indicando `--default-character-set=utf8mb4` para que la `ñ` y las tildes se
> guarden y se vean bien.

```bash
mysql -u TU_USUARIO -p --default-character-set=utf8mb4 < Database/mesa_ayuda.sql
```

En Windows, si `mysql` no está en el PATH, use la ruta completa, por ejemplo:
`"C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe" -u root -p --default-character-set=utf8mb4 < Database\mesa_ayuda.sql`.
En HeidiSQL: *Archivo → Ejecutar archivo SQL…* y elegir codificación UTF-8.

Comprobación opcional (deben salir 16 tickets en cada estado):
```sql
SELECT e.nombre, COUNT(t.id) FROM mesa_ayuda.estados e
LEFT JOIN mesa_ayuda.tickets t ON t.estado_id = e.id GROUP BY e.id, e.nombre;
```

## Configuración de la conexión
La cadena de conexión se llama `MesaAyuda`. En `appsettings.json` solo hay un valor de ejemplo (`Password=CAMBIAR`).
**No escriba su contraseña real en el repositorio.** Use *user secrets*, desde la carpeta del proyecto:

```bash
dotnet user-secrets set "ConnectionStrings:MesaAyuda" "Server=localhost;Port=3306;Database=mesa_ayuda;User ID=TU_USUARIO;Password=TU_CONTRASEÑA;"
```

También sirve una variable de entorno: `ConnectionStrings__MesaAyuda`.

## Ejecución
```bash
dotnet run
```
Abrir http://localhost:5080

## Funciones
**Tickets** (página principal)
- Registrar tickets con título, descripción (máximo 500 caracteres), categoría y prioridad; reciben un ID, la fecha de creación y nacen en el estado inicial (Abierto) sin responsable.
- Listado con filtros por estado, categoría y responsable (con "Quitar filtros" y aviso si no hay coincidencias); nombres comprensibles de categoría, estado y responsable.
- Cantidades del conjunto completo: total, pendientes de resolución, concluidos y distribución por estado; se actualizan después de cada operación y no cambian con los filtros.
- Detalle del ticket seleccionado, con su responsable, fechas, historial de estados y comentarios.
- Editar título, descripción, categoría y prioridad de un ticket pendiente (solo ese ticket, sin duplicarlo).
- Asignar, cambiar o retirar el responsable; solo técnicos activos.
- Cambiar de estado con un motivo obligatorio, cerrar con resolución y reabrir.
- Agregar comentarios (también a tickets cerrados; no cambian el estado).
- Eliminar con confirmación, solo tickets sin cambios de estado ni comentarios.

**Técnicos** (`/tecnicos`): registrar, consultar, editar nombre y especialidad, activar y desactivar.

**Categorías** (`/categorias`): registrar, consultar y renombrar. Renombrar no requiere editar tickets.

**Reportes** (`/reportes`): carga de trabajo por técnico y resolución por categoría, con filtros y descarga en PDF. Ver [`docs/reportes.md`](docs/reportes.md).

## Reglas de estados
Estados definidos en la base: **Abierto** (inicial), **En proceso** y **Cerrado** (final). Los dos primeros son "pendientes de resolución".

| Situación | Regla |
|---|---|
| Ticket nuevo | Nace en Abierto y sin responsable. |
| Cambio entre estados pendientes | Permitido (Abierto ↔ En proceso) con un motivo obligatorio (máximo 500 caracteres). Queda en el historial con estado anterior, estado nuevo, fecha y hora, y motivo. |
| Elegir el mismo estado actual | Se rechaza con una explicación y no se registra ningún cambio. |
| Cerrar | El ticket debe tener un responsable **activo** y se debe indicar la resolución (es el motivo del cambio). La fecha de cierre la asigna la aplicación y no puede ser anterior a la creación. Si falta responsable o está inactivo, se rechaza y pide asignar un técnico activo. |
| Ticket cerrado | Permite consulta, comentarios y reapertura. Para editar sus datos o cambiar su responsable se debe reabrir primero. |
| Reabrir | Pasa a En proceso con un motivo obligatorio y queda registrado como un cambio de estado. Es el mismo ticket, con sus comentarios y todo su seguimiento. Se elimina el cierre vigente; las fechas y explicaciones de cierres anteriores siguen en el historial. Si vuelve a cerrarse se registra una nueva fecha y explicación sin sobrescribir las anteriores. |
| Responsable al reabrir | Se conserva si sigue activo. Si está inactivo, el ticket queda sin asignar y la aplicación lo informa. Si ya estaba sin asignar, sigue así. La reapertura nunca se rechaza por falta de responsable. |
| Técnico inactivo | No recibe nuevas asignaciones; conserva los tickets que ya tenía y estos siguen siendo consultables y se pueden reasignar a otro técnico activo. |
| Eliminar un ticket | Solo si no tiene cambios de estado ni comentarios, y con confirmación (cancelar no modifica nada). Si tiene seguimiento, se informa que se conserva. |
| Operación fallida | El cambio de estado y su registro en el historial se guardan en **una sola transacción**: nunca queda uno sin el otro. |

## Estructura del proyecto
- `Models/`: `Ticket` (reglas y encapsulamiento) y los registros `Categoria`, `Estado`, `Tecnico`, `CambioEstado`, `Comentario` y los de los reportes.
- `Data/`: `TicketRepository` (ADO.NET, comandos parametrizados, transacción en el cambio de estado).
- `Services/`: `TicketService` (coordina modelo y repositorio, valida las reglas y traduce errores) y `Resultado`.
- `Components/Pages/`: `Tickets.razor`, `Tecnicos.razor`, `Categorias.razor`, `Reportes.razor`, `ReporteCarga.razor`, `ReporteResolucion.razor`.
- `Database/mesa_ayuda.sql`: creación de la base y datos de muestra.
- `docs/`: [diseño y justificación de la base de datos](docs/diseno-bd.md), [diagrama](docs/diagrama-bd.png) y [reportes](docs/reportes.md).

Las responsabilidades están separadas: la interfaz muestra y recoge datos, el servicio aplica las reglas al procesar cada operación (no solo en
pantalla) y el repositorio es el único que ejecuta SQL. Un `Resultado` distingue Éxito, Inválido (regla rechazada) y Fallo (error de ejecución), de
modo que una operación rechazada o fallida nunca se presenta como exitosa.

## Seguridad
- Todos los comandos SQL usan parámetros; no se concatenan valores en las sentencias.
- La contraseña de la base de datos no está en el repositorio (user secrets o variable de entorno).
- Los datos de muestra son ficticios; el repositorio no contiene información personal real.

## Diseño de la base de datos
Diagrama, relaciones, cardinalidades, decisiones y consultas de ejemplo en [`docs/diseno-bd.md`](docs/diseno-bd.md).

![Diagrama de la base de datos](docs/diagrama-bd.png)

## Mejoras
### Respecto al Hito 2
- Los estados dejaron de ser un texto fijo (Abierto/Cerrado) y pasaron a una tabla, con estado intermedio y reapertura.
- Nuevas tablas `tecnicos`, `cambios_estado` y `comentarios`; asignación de responsables y técnicos activos/inactivos.
- Historial de cambios de estado con motivo, cierre con resolución y reapertura que conserva todo el seguimiento.
- Mantenimiento de categorías y de técnicos desde la interfaz, con navegación entre secciones.
- Regla de conservación: no se eliminan tickets con seguimiento.
- Dos reportes con filtros y PDF.
- Cambio de estado e historial dentro de una transacción.

### A partir de la retroalimentación anterior
* **Observación 1:** Faltaba documentar las cardinalidades y la justificación del diseño de la base de datos.
  * **Mejora aplicada:** Se agregó el diagrama ER en `docs/diagrama-bd.png` / `.svg` y la justificación completa en `docs/diseno-bd.md`.
* **Observación 2:** Se pidió mejorar el manejo de errores y validaciones cuando no hay coincidencias o falla la conexión.
  * **Mejora aplicada:** Se diferenciaron los mensajes de aviso (sin coincidencias vs. error de conexión a MySQL) y se agregaron validaciones en los formularios y filtros de reportes.## 

Limitaciones conocidas
- No hay autenticación de usuarios ni registro de quién hizo cada cambio o comentario.
- Solo se conserva el responsable **actual**; no hay historial de reasignaciones.
- Los comentarios no se editan ni se eliminan, y las categorías no se eliminan (no se requiere).
- El filtro de responsable lista técnicos; no incluye una opción "sin asignar" (los tickets sin responsable se ven en el listado y en el reporte de carga).
- No hay paginación del listado.
- El PDF de los reportes se obtiene con la impresión del navegador ("Guardar como PDF").
- Las fechas usan la hora local del servidor, sin manejo de zonas horarias.
- Editar un ticket no detecta si otra persona lo modificó al mismo tiempo (el cambio de estado sí lo detecta).
- Volver a ejecutar el script borra y recrea la base: se pierden los cambios hechos desde la aplicación.
- No hay pruebas automatizadas; las comprobaciones se hicieron manualmente con los datos de muestra.

## Entrega
La versión final está identificada con el tag `entrega-final` en GitHub.
