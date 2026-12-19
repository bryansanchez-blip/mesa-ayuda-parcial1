# Reportes de la mesa de ayuda

La aplicación ofrece dos reportes, accesibles desde el menú **Reportes**. Ambos se calculan en la base de datos
con consultas parametrizadas sobre los datos guardados (no sobre datos en memoria), se pueden filtrar, indican
el criterio aplicado y se pueden obtener en PDF.

**Cómo obtener el PDF:** en cada reporte, pulsar **Descargar PDF**. Se abre el diálogo de impresión del
navegador; elegir **Guardar como PDF**. El PDF conserva el criterio y los resultados mostrados en la vista,
oculta el menú y los controles, repite los encabezados de columna en cada página y muestra el total general
una sola vez, al final.

**Errores y sin coincidencias:** si no hay datos para el criterio elegido se muestra el aviso «No hay tickets…»
(sin tablas). Si falla la consulta a la base de datos se muestra un mensaje de error distinto y no se presenta
ningún resultado.

---

## Reporte 1. Carga de trabajo por técnico (`/reportes/carga-tecnicos`)

| | |
|---|---|
| **Pregunta** | ¿Cuántos tickets pendientes de resolución tiene cada técnico y cómo se reparten por prioridad? |
| **Quién lo usa** | La persona responsable de la mesa de ayuda. |
| **Decisión que facilita** | A qué técnico conviene asignar el próximo ticket y cuántos tickets siguen sin responsable. |
| **Filtros** | Prioridad (Baja, Media, Alta) y categoría. |

**Resumen (una fila por técnico y una fila «Sin asignar»):**
- *Pendientes*: tickets cuyo estado **no** es final (no están cerrados) y que tienen a ese técnico como responsable actual.
- *Alta / Media / Baja*: esos mismos pendientes separados por prioridad. Alta + Media + Baja = Pendientes.
- *Sin asignar*: pendientes sin responsable. Los técnicos sin tickets aparecen con 0.
- *Total general*: suma de la columna; coincide con la cantidad de tickets del detalle.
- Orden: técnicos activos primero y, entre ellos, de menos a más pendientes (el primero es el que tiene menos carga).

**Detalle:** los tickets pendientes que forman el resumen, de mayor a menor prioridad.

## Reporte 2. Resolución por categoría (`/reportes/resolucion-categorias`)

| | |
|---|---|
| **Pregunta** | ¿En qué categorías se concentran los tickets de un periodo, cuántos se cerraron, cuántos se reabrieron y cuánto tarda en resolverse cada categoría? |
| **Quién lo usa** | La persona responsable de la mesa de ayuda. |
| **Decisión que facilita** | Dónde reforzar el servicio y qué categorías tienen soluciones que no se sostienen (reaperturas). |
| **Filtros** | Periodo (fecha de creación del ticket, desde y hasta, ambos días incluidos) y categoría. |

**Resumen (una fila por categoría, incluidas las que no tienen tickets):**
- *Creados*: tickets de la categoría creados dentro del periodo.
- *Pendientes* / *Cerrados*: de esos tickets, cuántos están hoy en un estado no final o final.
- *Reaperturas*: cantidad de cambios de estado de esos tickets cuyo estado anterior era final (un cierre que se reabrió). Un ticket reabierto varias veces suma varias.
- *Días promedio de resolución*: promedio de (fecha de cierre − fecha de creación) en días, solo de los tickets con cierre vigente. Un ticket reabierto no tiene cierre vigente y no entra en el promedio hasta que vuelva a cerrarse. Se muestra «-» si no hay ninguno.
- *Total general*: suma de las columnas; el promedio general se calcula sobre todos los tickets cerrados del detalle.

**Detalle:** los tickets del periodo con categoría, prioridad, estado, fechas y reaperturas.

---

## Comprobación con los datos de muestra (`Database/mesa_ayuda.sql`)

### Reporte 1, sin filtros (32 pendientes)

| Técnico | Condición | Pendientes | Alta | Media | Baja |
|---|---|---|---|---|---|
| Sofía Castillo (Software) | Activo | 0 | 0 | 0 | 0 |
| Luis Pérez (Hardware) | Activo | 3 | 0 | 3 | 0 |
| Carlos Gómez (Software) | Activo | 4 | 1 | 3 | 0 |
| Carlos Gómez (Accesos y seguridad) | Activo | 4 | 0 | 4 | 0 |
| Ana Morales (Redes) | Activo | 5 | 1 | 4 | 0 |
| María Rojas (Hardware) | Inactivo | 2 | 1 | 0 | 1 |
| Sin asignar | - | 14 | 0 | 1 | 13 |
| **Total** | | **32** | **3** | **15** | **14** |

- Prioridad = Alta: total 3 (Ana Morales 1, Carlos Gómez de Software 1, María Rojas 1).
- Prioridad = Alta y categoría = Otros: **sin coincidencias** (la categoría no tiene tickets).
- Categoría = Red: 8 pendientes (Ana Morales 2, Carlos Gómez de Accesos 3, sin asignar 3).

### Reporte 2, sin filtros (48 tickets)

| Categoría | Creados | Pendientes | Cerrados | Reaperturas | Días promedio |
|---|---|---|---|---|---|
| Hardware | 14 | 9 | 5 | 1 | 4,5 |
| Red | 12 | 8 | 4 | 1 | 3,1 |
| Accesos | 11 | 7 | 4 | 0 | 2,8 |
| Software | 11 | 8 | 3 | 0 | 4,3 |
| Otros | 0 | 0 | 0 | 0 | - |
| **Total** | **48** | **32** | **16** | **2** | **≈ 3,7** |

- Las 2 reaperturas son del ticket 5 (Red) y del ticket 6 (Hardware).
- Periodo 01/11/2026 a 30/11/2026: 17 tickets creados (Hardware 5, Red 5, Accesos 4, Software 3) y 2 reaperturas.
- Periodo en 2025: **sin coincidencias**.
- Categoría = Red: 12 creados, 8 pendientes, 4 cerrados, 1 reapertura.

### Pruebas de comportamiento
1. **Filtros:** aplicar un filtro cambia el criterio mostrado y solo aparecen los datos de esa selección; «Quitar filtros» vuelve al conjunto completo.
2. **Sin coincidencias:** reporte 1 con Prioridad = Alta y Categoría = Otros; reporte 2 con un periodo de 2025.
3. **Más de una página:** sin filtros, el detalle del reporte 1 tiene 32 tickets y el del reporte 2 tiene 48; al guardar como PDF se ocupa más de una página y los encabezados de columna se repiten en cada una.
4. **Error al obtener datos:** detener MySQL y abrir un reporte debe mostrar un mensaje de error, no «sin coincidencias».
5. **Coherencia:** el total general del resumen debe coincidir con la cantidad de tickets del detalle.
