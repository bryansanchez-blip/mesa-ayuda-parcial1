# Diseño y justificación de la base de datos

Base de datos `mesa_ayuda` (MySQL 8, motor InnoDB, `utf8mb4`). Script de creación y datos de muestra:
`Database/mesa_ayuda.sql`. Este documento describe la estructura **realmente implementada** en ese script
y usada por la aplicación.

## Diagrama

![Diagrama entidad-relación de mesa_ayuda](diagrama-bd.png)

El mismo diagrama en formato vectorial: [`diagrama-bd.svg`](diagrama-bd.svg).

```mermaid
erDiagram
    categorias ||--o{ tickets : "clasifica"
    estados ||--o{ tickets : "estado actual"
    tecnicos |o--o{ tickets : "responsable actual"
    tickets ||--o{ cambios_estado : "historial"
    tickets ||--o{ comentarios : "comentarios"
    estados ||--o{ cambios_estado : "estado anterior"
    estados ||--o{ cambios_estado : "estado nuevo"

    categorias {
        int id PK
        varchar nombre UK
    }
    estados {
        int id PK
        varchar nombre UK
        bool es_inicial
        bool es_final
        bool es_reapertura
    }
    tecnicos {
        int id PK
        varchar nombre
        varchar especialidad
        bool activo
    }
    tickets {
        int id PK
        varchar titulo
        text descripcion
        int categoria_id FK
        varchar prioridad
        int estado_id FK
        int tecnico_id FK "NULL = sin asignar"
        datetime fecha_creacion
        datetime fecha_cierre "NULL = sin cierre vigente"
    }
    cambios_estado {
        int id PK
        int ticket_id FK
        int estado_anterior_id FK
        int estado_nuevo_id FK
        datetime fecha_cambio
        varchar motivo
    }
    comentarios {
        int id PK
        int ticket_id FK
        text texto
        datetime fecha_registro
    }
```

## Relaciones y cardinalidades

| Relación | Cardinalidad | Qué significa |
|---|---|---|
| `categorias` → `tickets` | 1 a N | Un ticket tiene exactamente una categoría; una categoría puede estar en muchos tickets (o ninguno). |
| `estados` → `tickets` | 1 a N | Un ticket está siempre en exactamente un estado (el actual). |
| `tecnicos` → `tickets` | 0..1 a N | Un ticket tiene **como máximo un** responsable actual (o ninguno); un técnico puede tener muchos tickets o ninguno. |
| `tickets` → `cambios_estado` | 1 a N | Un ticket acumula todos sus cambios de estado; cada cambio pertenece a un solo ticket. |
| `tickets` → `comentarios` | 1 a N | Un ticket puede tener muchos comentarios; cada comentario pertenece a un solo ticket. |
| `estados` → `cambios_estado` (dos veces) | 1 a N | Cada cambio guarda el estado anterior y el nuevo, ambos de la tabla `estados`. |

Todas las llaves foráneas usan `ON DELETE RESTRICT` y `ON UPDATE RESTRICT`.

## Tablas

- **`categorias`**: catálogo mantenido desde la interfaz. `nombre` es único.
- **`estados`**: catálogo del flujo. Las banderas `es_inicial`, `es_final` y `es_reapertura` indican el estado en que nace
  un ticket, el estado de cierre y el estado al que pasa un ticket reabierto. Datos actuales: Abierto (inicial), En proceso (reapertura) y Cerrado (final).
- **`tecnicos`**: personal técnico. Se distinguen por `id` (puede haber dos con el mismo nombre). `activo` indica si puede recibir asignaciones.
- **`tickets`**: la solicitud. Guarda sus datos, su estado actual (`estado_id`), su responsable actual (`tecnico_id`, opcional) y el
  cierre **vigente** (`fecha_cierre`, opcional).
- **`cambios_estado`**: historial. Una fila por cada cambio de estado, con estado anterior, estado nuevo, fecha y motivo.
- **`comentarios`**: comentarios de atención de cada ticket, con su fecha de registro.

## Decisiones de diseño y su justificación

1. **Los estados son una tabla, no texto fijo.** El estado pasó de un `VARCHAR` con `CHECK` (Abierto/Cerrado) a la tabla `estados`.
   Así se pueden definir estados intermedios sin cambiar el código, el historial referencia estados por llave foránea (no puede
   guardar un estado que no existe) y "pendiente de resolución" se calcula con `es_final = 0` en lugar de comparar nombres.
2. **Categorías y técnicos se referencian por id.** Los tickets solo guardan `categoria_id` y `tecnico_id`. Renombrar una categoría o un
   técnico cambia una sola fila y todas las consultas muestran el nombre nuevo, sin editar tickets ni perder relaciones.
3. **El historial se agrega, nunca se modifica.** `cambios_estado` solo recibe `INSERT`. Cambiar el estado no sobrescribe los cambios
   anteriores, y el historial sobrevive a reiniciar la aplicación. La aplicación no ofrece editar ni borrar cambios.
4. **Cierre y reapertura no necesitan tablas extra.** Un cierre es un cambio hacia un estado final y una reapertura es un cambio desde un
   estado final. Todos los cierres anteriores (con su fecha y su explicación de resolución, que es el motivo del cambio) permanecen en
   `cambios_estado`. `tickets.fecha_cierre` guarda solo el cierre vigente: se llena al cerrar y queda en `NULL` al reabrir.
5. **El responsable actual es una columna opcional del ticket (relación 0..1 a N).** Un ticket sin asignar tiene `tecnico_id = NULL`.
   Un solo responsable actual por ticket cumple el requisito y evita una tabla intermedia de asignaciones, que solo haría falta si se
   pidiera conservar el historial de reasignaciones.
6. **Los técnicos no se borran, se desactivan.** `activo = 0` impide nuevas asignaciones, pero los tickets que ya tenía conservan su
   responsable y siguen siendo consultables. Como además la llave foránea es `RESTRICT`, la base impide borrar un técnico con tickets.
7. **`RESTRICT` en todas las llaves foráneas.** La base no deja asignaciones, comentarios ni cambios apuntando a registros inexistentes,
   y tampoco deja borrar un ticket que tiene historial o comentarios, aunque la interfaz fallara. No se usa `CASCADE`: borrar en cascada
   destruiría seguimiento que debe conservarse.
8. **Restricciones `CHECK` para datos básicos:** títulos, descripciones, motivos, comentarios y nombres no pueden estar vacíos ni ser solo
   espacios; la prioridad es Baja, Media o Alta; `fecha_cierre` no puede ser anterior a `fecha_creacion`; un cambio de estado no puede
   dejar el mismo estado. Son una segunda barrera además de la validación de la aplicación.
9. **Fechas asignadas por la aplicación.** La fecha de creación, de cada cambio, del cierre y de cada comentario se escribe al procesar la
   operación (en el cierre, `fecha_cierre` y la fecha del cambio son el mismo instante). La interfaz no permite introducirlas.
10. **Tercera forma normal.** Cada dato se guarda una sola vez: nombres de categorías, estados y técnicos viven en su tabla; los tickets no
    repiten nombres. Lo que se muestra (por ejemplo, "Responsable: Ana Morales") se obtiene con `JOIN`.

## Cómo el diseño permite cumplir las reglas

| Regla del enunciado | Cómo la cumple el diseño |
|---|---|
| Renombrar una categoría o técnico sin editar tickets | Los tickets guardan solo el id; se actualiza una fila. |
| Distinguir técnicos con el mismo nombre | La llave primaria es `id`; `nombre` no es único (hay dos "Carlos Gómez" en los datos de muestra). |
| Registrar un técnico sin tickets | `tecnicos` es independiente; la relación con `tickets` es opcional. |
| Un solo responsable actual, o ninguno | `tickets.tecnico_id` es una sola columna que admite `NULL`. |
| Técnico inactivo no recibe asignaciones pero conserva sus tickets | `tecnicos.activo`; la asignación exige técnico activo (servicio y sentencia SQL); los tickets existentes no se tocan. |
| El estado actual es el del último cambio y no se pierde el historial | `cambios_estado` solo recibe inserciones; el cambio de estado y su registro se guardan en **una sola transacción**. |
| Cierres y reaperturas conservados | Son filas del historial; `fecha_cierre` guarda solo el vigente. |
| Un ticket con seguimiento no se elimina | `RESTRICT` desde `cambios_estado` y `comentarios`, más la comprobación del servicio con mensaje explicativo. |
| Comentarios de un ticket, también cerrado, sin cambiar su estado | `comentarios` es independiente del estado; insertar un comentario no modifica `tickets`. |
| Los reportes se calculan sobre datos persistidos | Consultas con `JOIN`, `GROUP BY` y filtros parametrizados sobre estas tablas (ver `docs/reportes.md`). |

## Consultas de datos relacionados

Datos de un ticket con los nombres de sus relaciones (el responsable es `LEFT JOIN` porque puede faltar):
```sql
SELECT t.id, t.titulo, c.nombre AS categoria, e.nombre AS estado,
       COALESCE(te.nombre, 'Sin asignar') AS responsable
FROM tickets t
INNER JOIN categorias c ON c.id = t.categoria_id
INNER JOIN estados e    ON e.id = t.estado_id
LEFT  JOIN tecnicos te  ON te.id = t.tecnico_id
WHERE t.id = 5;
```

Historial de un ticket en orden cronológico (ticket 6: cerrado, reabierto y cerrado otra vez):
```sql
SELECT ch.fecha_cambio, ea.nombre AS desde, en.nombre AS hasta, ch.motivo
FROM cambios_estado ch
INNER JOIN estados ea ON ea.id = ch.estado_anterior_id
INNER JOIN estados en ON en.id = ch.estado_nuevo_id
WHERE ch.ticket_id = 6
ORDER BY ch.fecha_cambio, ch.id;
```

Todos los cierres de un ticket, con su explicación de resolución:
```sql
SELECT ch.fecha_cambio AS fecha_cierre, ch.motivo AS resolucion
FROM cambios_estado ch
INNER JOIN estados en ON en.id = ch.estado_nuevo_id
WHERE ch.ticket_id = 6 AND en.es_final = 1
ORDER BY ch.fecha_cambio;
```

Tickets asignados a un técnico (el técnico 1, Ana Morales, tiene los tickets 3, 5 y 12 entre otros):
```sql
SELECT t.id, t.titulo, e.nombre AS estado
FROM tickets t INNER JOIN estados e ON e.id = t.estado_id
WHERE t.tecnico_id = 1 ORDER BY t.id;
```

Coherencia: tickets cuyo estado actual no coincide con su último cambio (debe devolver 0):
```sql
SELECT COUNT(*) FROM tickets t
INNER JOIN cambios_estado c ON c.ticket_id = t.id
WHERE c.id = (SELECT MAX(c2.id) FROM cambios_estado c2 WHERE c2.ticket_id = t.id)
  AND c.estado_nuevo_id <> t.estado_id;
```

## Reglas que la base no puede garantizar sola

Algunas reglas dependen de datos de varias tablas a la vez y se protegen en `TicketService`/`Ticket` y en las propias sentencias SQL:
- No asignar un ticket a un técnico inactivo (la sentencia `UPDATE` exige `activo = 1`).
- Cerrar solo con responsable activo (el `UPDATE` de cierre lo exige) y con motivo.
- Que `tickets.estado_id` corresponda al último cambio (se escribe todo dentro de una transacción y el `UPDATE` solo actúa si el ticket sigue en el estado leído).
- Que `fecha_cierre` exista solo mientras el ticket está en un estado final.

## Limitaciones del diseño

- Solo se conserva el responsable **actual**; no hay historial de reasignaciones.
- No hay tabla de usuarios: no se registra quién hizo cada cambio o comentario.
- Los estados se pueden ampliar con datos, pero la interfaz de cambio de estado ofrece los estados no finales y las acciones de cerrar y reabrir; no hay pantalla para administrar estados.
- No se pueden eliminar categorías (no se pide) ni técnicos (se desactivan).
