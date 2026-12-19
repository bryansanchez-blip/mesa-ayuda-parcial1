-- =====================================================================
-- Mesa de ayuda - Proyecto final (Programación III)
-- Script de creación de la base de datos y datos ficticios de muestra
-- =====================================================================
-- Ejecutar (desde la raíz del repositorio):
--   mysql -u TU_USUARIO -p --default-character-set=utf8mb4 < Database/mesa_ayuda.sql
--
-- ADVERTENCIA: este script ELIMINA y vuelve a crear la base `mesa_ayuda`.
-- Úselo solo para preparar o reiniciar la base de demostración.
-- Todos los datos son ficticios.
-- =====================================================================

DROP DATABASE IF EXISTS mesa_ayuda;
CREATE DATABASE mesa_ayuda
    CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE mesa_ayuda;

-- ---------------------------------------------------------------------
-- 1) Catálogos
-- ---------------------------------------------------------------------

-- Categorías: se mantienen (registrar / consultar / renombrar) sin depender de los tickets.
-- Los tickets guardan solo categoria_id, así que renombrar una categoría no toca los tickets.
CREATE TABLE categorias (
    id     INT         NOT NULL AUTO_INCREMENT,
    nombre VARCHAR(50) NOT NULL,
    PRIMARY KEY (id),
    CONSTRAINT uq_categorias_nombre UNIQUE (nombre),
    CONSTRAINT ck_categorias_nombre CHECK (CHAR_LENGTH(TRIM(nombre)) > 0)
) ENGINE=InnoDB;

-- Estados del flujo de atención, definidos como datos (no fijos en el código):
--   es_inicial    : estado en que nace todo ticket nuevo.
--   es_final      : estado de ticket concluido (cerrado). Los demás son "pendientes de resolución".
--   es_reapertura : estado al que pasa un ticket cerrado cuando se reabre.
CREATE TABLE estados (
    id            INT         NOT NULL AUTO_INCREMENT,
    nombre        VARCHAR(30) NOT NULL,
    es_inicial    TINYINT(1)  NOT NULL DEFAULT 0,
    es_final      TINYINT(1)  NOT NULL DEFAULT 0,
    es_reapertura TINYINT(1)  NOT NULL DEFAULT 0,
    PRIMARY KEY (id),
    CONSTRAINT uq_estados_nombre UNIQUE (nombre)
) ENGINE=InnoDB;

-- Técnicos: el id (no el nombre) los distingue, por eso puede haber dos con el mismo nombre.
-- Un técnico nunca se elimina: se desactiva (activo = 0) y conserva sus tickets.
CREATE TABLE tecnicos (
    id           INT          NOT NULL AUTO_INCREMENT,
    nombre       VARCHAR(80)  NOT NULL,
    especialidad VARCHAR(60)  NOT NULL,
    activo       TINYINT(1)   NOT NULL DEFAULT 1,
    PRIMARY KEY (id),
    CONSTRAINT ck_tecnicos_nombre       CHECK (CHAR_LENGTH(TRIM(nombre)) > 0),
    CONSTRAINT ck_tecnicos_especialidad CHECK (CHAR_LENGTH(TRIM(especialidad)) > 0),
    CONSTRAINT ck_tecnicos_activo       CHECK (activo IN (0, 1))
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- 2) Tickets
-- ---------------------------------------------------------------------
-- tecnico_id NULL = sin asignar (un ticket tiene como máximo UN responsable actual).
-- fecha_cierre es el cierre VIGENTE: NULL si el ticket no está cerrado (p. ej. tras reabrirlo).
-- Los cierres anteriores no se pierden: quedan en cambios_estado.
-- Todas las llaves foráneas son RESTRICT: la base impide dejar registros huérfanos.
CREATE TABLE tickets (
    id             INT          NOT NULL AUTO_INCREMENT,
    titulo         VARCHAR(100) NOT NULL,
    descripcion    TEXT         NOT NULL,
    categoria_id   INT          NOT NULL,
    prioridad      VARCHAR(10)  NOT NULL,
    estado_id      INT          NOT NULL,
    tecnico_id     INT          NULL,
    fecha_creacion DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    fecha_cierre   DATETIME     NULL,
    PRIMARY KEY (id),
    CONSTRAINT fk_tickets_categoria FOREIGN KEY (categoria_id) REFERENCES categorias (id) ON DELETE RESTRICT ON UPDATE RESTRICT,
    CONSTRAINT fk_tickets_estado    FOREIGN KEY (estado_id)    REFERENCES estados (id)    ON DELETE RESTRICT ON UPDATE RESTRICT,
    CONSTRAINT fk_tickets_tecnico   FOREIGN KEY (tecnico_id)   REFERENCES tecnicos (id)   ON DELETE RESTRICT ON UPDATE RESTRICT,
    CONSTRAINT ck_tickets_titulo      CHECK (CHAR_LENGTH(TRIM(titulo)) > 0),
    CONSTRAINT ck_tickets_descripcion CHECK (CHAR_LENGTH(TRIM(descripcion)) > 0),
    CONSTRAINT ck_tickets_prioridad   CHECK (prioridad IN ('Baja', 'Media', 'Alta')),
    CONSTRAINT ck_tickets_cierre      CHECK (fecha_cierre IS NULL OR fecha_cierre >= fecha_creacion),
    INDEX idx_tickets_estado  (estado_id),
    INDEX idx_tickets_tecnico (tecnico_id),
    INDEX idx_tickets_categoria (categoria_id)
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- 3) Seguimiento
-- ---------------------------------------------------------------------

-- Historial de cambios de estado. Solo se agregan filas: nunca se editan ni se borran.
-- Un cierre es un cambio hacia un estado final; una reapertura es un cambio desde un estado final.
-- El motivo de un cambio hacia el estado final sirve como explicación de la resolución.
-- El estado actual del ticket (tickets.estado_id) debe coincidir con el último cambio;
-- la aplicación escribe ambos dentro de una misma transacción.
CREATE TABLE cambios_estado (
    id                 INT          NOT NULL AUTO_INCREMENT,
    ticket_id          INT          NOT NULL,
    estado_anterior_id INT          NOT NULL,
    estado_nuevo_id    INT          NOT NULL,
    fecha_cambio       DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    motivo             VARCHAR(500) NOT NULL,
    PRIMARY KEY (id),
    CONSTRAINT fk_cambios_ticket   FOREIGN KEY (ticket_id)          REFERENCES tickets (id) ON DELETE RESTRICT ON UPDATE RESTRICT,
    CONSTRAINT fk_cambios_anterior FOREIGN KEY (estado_anterior_id) REFERENCES estados (id) ON DELETE RESTRICT ON UPDATE RESTRICT,
    CONSTRAINT fk_cambios_nuevo    FOREIGN KEY (estado_nuevo_id)    REFERENCES estados (id) ON DELETE RESTRICT ON UPDATE RESTRICT,
    CONSTRAINT ck_cambios_motivo     CHECK (CHAR_LENGTH(TRIM(motivo)) > 0),
    CONSTRAINT ck_cambios_distintos  CHECK (estado_anterior_id <> estado_nuevo_id),
    INDEX idx_cambios_ticket_fecha (ticket_id, fecha_cambio, id)
) ENGINE=InnoDB;

-- Comentarios de atención: varios por ticket, no cambian el estado, solo se agregan.
CREATE TABLE comentarios (
    id             INT      NOT NULL AUTO_INCREMENT,
    ticket_id      INT      NOT NULL,
    texto          TEXT     NOT NULL,
    fecha_registro DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (id),
    CONSTRAINT fk_comentarios_ticket FOREIGN KEY (ticket_id) REFERENCES tickets (id) ON DELETE RESTRICT ON UPDATE RESTRICT,
    CONSTRAINT ck_comentarios_texto CHECK (CHAR_LENGTH(TRIM(texto)) > 0),
    INDEX idx_comentarios_ticket_fecha (ticket_id, fecha_registro, id)
) ENGINE=InnoDB;

-- =====================================================================
-- DATOS FICTICIOS DE MUESTRA
-- =====================================================================

INSERT INTO categorias (id, nombre) VALUES
    (1, 'Hardware'),
    (2, 'Software'),
    (3, 'Red'),
    (4, 'Accesos'),
    (5, 'Otros');            -- sin tickets: permite probar renombrar una categoría sin uso

INSERT INTO estados (id, nombre, es_inicial, es_final, es_reapertura) VALUES
    (1, 'Abierto',    1, 0, 0),
    (2, 'En proceso', 0, 0, 1),   -- los tickets reabiertos continúan aquí
    (3, 'Cerrado',    0, 1, 0);

INSERT INTO tecnicos (id, nombre, especialidad, activo) VALUES
    (1, 'Ana Morales',  'Redes',                1),
    (2, 'Luis Pérez',   'Hardware',             1),
    (3, 'Carlos Gómez', 'Software',             1),   -- mismo nombre que el 4, distinta persona
    (4, 'Carlos Gómez', 'Accesos y seguridad',  1),
    (5, 'María Rojas',  'Hardware',             0),   -- INACTIVA con tickets asignados
    (6, 'Sofía Castillo','Software',            1);   -- activa, sin tickets asignados

-- ---------------------------------------------------------------------
-- Tickets de casos específicos (ids 1 a 12)
-- ---------------------------------------------------------------------
INSERT INTO tickets (id, titulo, descripcion, categoria_id, prioridad, estado_id, tecnico_id, fecha_creacion, fecha_cierre) VALUES
 -- 1: sin asignar, sin historial ni comentarios -> es el único que se puede eliminar
 (1,  'Impresora no imprime',            'La impresora del segundo piso no responde.',                         1, 'Media', 1, NULL, '2026-11-23 08:10:00', NULL),
 -- 2: en proceso, con responsable activo, historial y comentario
 (2,  'No abre el correo',               'Outlook se cierra al iniciar.',                                      2, 'Alta',  2, 3,    '2026-11-24 09:15:00', NULL),
 -- 3: cerrado normal (Abierto -> En proceso -> Cerrado)
 (3,  'Wi-Fi intermitente',              'La red de la sala de reuniones se cae cada hora.',                   3, 'Alta',  3, 1,    '2026-11-10 08:30:00', '2026-11-12 15:40:00'),
 -- 4: cerrado directamente desde Abierto; tiene un comentario posterior al cierre
 (4,  'Restablecer contraseña',          'El usuario olvidó su contraseña del sistema.',                       4, 'Baja',  3, 4,    '2026-11-18 14:00:00', '2026-11-18 14:20:00'),
 -- 5: REABIERTO una vez (cierre anterior conservado en el historial, sin cierre vigente)
 (5,  'Servidor de archivos lento',      'Abrir carpetas compartidas tarda más de un minuto.',                 3, 'Alta',  2, 1,    '2026-11-02 08:00:00', NULL),
 -- 6: cerrado, reabierto y cerrado de nuevo (dos cierres en el historial)
 (6,  'Monitor parpadea',                'La pantalla del puesto 14 parpadea cada pocos segundos.',            1, 'Media', 3, 2,    '2026-11-03 09:00:00', '2026-11-12 17:00:00'),
 -- 7: en proceso con técnica INACTIVA (conserva su responsable)
 (7,  'Teclado con teclas dañadas',      'Varias teclas del teclado de contabilidad no responden.',            1, 'Baja',  2, 5,    '2026-11-16 09:00:00', NULL),
 -- 8: abierto con técnica INACTIVA, sin historial (asignar no genera cambio de estado)
 (8,  'Laptop no enciende',              'La laptop de gerencia no enciende ni con el cargador.',              1, 'Alta',  1, 5,    '2026-11-20 10:00:00', NULL),
 -- 9: cerrado cuyo técnico quedó inactivo luego (al reabrirlo debe quedar sin asignar)
 (9,  'Cambiar mouse defectuoso',        'El mouse del puesto 3 hace doble clic solo.',                        1, 'Baja',  3, 5,    '2026-10-20 09:00:00', '2026-10-21 11:00:00'),
 -- 10: sin historial pero CON comentario -> no se puede eliminar
 (10, 'Consulta sobre licencia',         'Se pregunta si la licencia del editor de PDF cubre dos equipos.',    2, 'Baja',  1, NULL, '2026-11-25 08:40:00', NULL),
 -- 11: abierto, asignado a técnico activo, sin historial ni comentarios (asignado pero eliminable)
 (11, 'Acceso a carpeta compartida',     'Se solicita acceso de lectura a la carpeta de contabilidad.',        4, 'Media', 1, 4,    '2026-11-26 13:00:00', NULL),
 -- 12: en proceso
 (12, 'Configurar VPN para teletrabajo', 'Se necesita acceso remoto seguro para una nueva colaboradora.',      3, 'Media', 2, 1,    '2026-11-23 15:00:00', NULL);

INSERT INTO cambios_estado (ticket_id, estado_anterior_id, estado_nuevo_id, fecha_cambio, motivo) VALUES
 (2,  1, 2, '2026-11-24 10:00:00', 'Se asigna a un técnico y se inicia el diagnóstico.'),
 (3,  1, 2, '2026-11-10 09:00:00', 'Se inicia la revisión del equipo de red.'),
 (3,  2, 3, '2026-11-12 15:40:00', 'Se reemplazó el punto de acceso de la sala de reuniones y la red quedó estable.'),
 (4,  1, 3, '2026-11-18 14:20:00', 'Contraseña restablecida y entregada al usuario por el canal verificado.'),
 (5,  1, 2, '2026-11-02 08:30:00', 'Se inicia el análisis del servidor.'),
 (5,  2, 3, '2026-11-04 16:00:00', 'Se liberó espacio en el disco del servidor y el acceso volvió a la normalidad.'),
 (5,  3, 2, '2026-11-09 10:00:00', 'Reapertura: la lentitud reapareció por las mañanas.'),
 (6,  1, 2, '2026-11-03 09:30:00', 'Se inicia el diagnóstico del monitor.'),
 (6,  2, 3, '2026-11-05 12:00:00', 'Se cambió el cable de video.'),
 (6,  3, 2, '2026-11-10 08:15:00', 'Reapertura: el parpadeo volvió también con otra computadora.'),
 (6,  2, 3, '2026-11-12 17:00:00', 'Se sustituyó el monitor por uno nuevo.'),
 (7,  1, 2, '2026-11-16 09:20:00', 'Se inicia la atención del ticket.'),
 (9,  1, 2, '2026-10-20 09:10:00', 'Se inicia la atención del ticket.'),
 (9,  2, 3, '2026-10-21 11:00:00', 'Mouse reemplazado por uno nuevo.'),
 (12, 1, 2, '2026-11-23 15:30:00', 'Se inicia la configuración del acceso remoto.');

INSERT INTO comentarios (ticket_id, texto, fecha_registro) VALUES
 (2,  'Se reinstaló Outlook; se monitorea si el cierre inesperado continúa.',            '2026-11-24 10:30:00'),
 (3,  'Se confirmó que las caídas coinciden con el reinicio del punto de acceso.',       '2026-11-11 11:00:00'),
 (4,  'El usuario confirmó que ya puede ingresar al sistema.',                           '2026-11-19 08:00:00'),
 (5,  'Se revisó el uso de disco: 96 % ocupado.',                                        '2026-11-03 10:00:00'),
 (5,  'El usuario reporta que la lentitud solo ocurre entre 8:00 y 9:00 a. m.',          '2026-11-09 11:00:00'),
 (6,  'Se probó el monitor en otro puesto con el mismo resultado.',                      '2026-11-10 09:00:00'),
 (10, 'Se solicitó al usuario el número de licencia para verificarla.',                  '2026-11-25 09:00:00');

-- ---------------------------------------------------------------------
-- Lote de 36 tickets adicionales (ids 13 a 48), para que listados y reportes
-- ocupen más de una página. Reparto por n:  n%3=0 Abierto, 1 En proceso, 2 Cerrado.
-- ---------------------------------------------------------------------
CREATE TEMPORARY TABLE tmp_numeros (n INT NOT NULL PRIMARY KEY);
INSERT INTO tmp_numeros (n)
SELECT a.d * 10 + b.d + 1
FROM (SELECT 0 AS d UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3) a
CROSS JOIN (SELECT 0 AS d UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3 UNION ALL SELECT 4
            UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7 UNION ALL SELECT 8 UNION ALL SELECT 9) b
WHERE a.d * 10 + b.d + 1 <= 36;

INSERT INTO tickets (id, titulo, descripcion, categoria_id, prioridad, estado_id, tecnico_id, fecha_creacion, fecha_cierre)
SELECT 12 + n,
       CONCAT('Solicitud de soporte de muestra #', 12 + n),
       CONCAT('Descripción ficticia de la solicitud de muestra número ', 12 + n, '.'),
       1 + (n - 1) % 4,                                   -- Hardware, Software, Red, Accesos
       ELT(1 + n % 3, 'Baja', 'Media', 'Alta'),
       1 + n % 3,                                         -- 1 Abierto, 2 En proceso, 3 Cerrado
       CASE WHEN n % 3 = 0 THEN NULL ELSE 1 + n % 4 END,  -- abiertos sin asignar; el resto, técnicos 1 a 4 (activos)
       TIMESTAMP('2026-10-01 08:00:00') + INTERVAL n DAY + INTERVAL (n % 8) HOUR,
       CASE WHEN n % 3 = 2
            THEN TIMESTAMP('2026-10-01 08:00:00') + INTERVAL n DAY + INTERVAL (n % 8) HOUR + INTERVAL (2 + n % 5) DAY
            ELSE NULL END
FROM tmp_numeros;

DROP TEMPORARY TABLE tmp_numeros;

-- Historial coherente para el lote: en proceso y cerrados pasaron Abierto -> En proceso;
-- los cerrados además pasaron En proceso -> Cerrado en su fecha de cierre.
INSERT INTO cambios_estado (ticket_id, estado_anterior_id, estado_nuevo_id, fecha_cambio, motivo)
SELECT id, 1, 2, fecha_creacion + INTERVAL 1 HOUR, 'Se inicia la atención del ticket.'
FROM tickets WHERE id > 12 AND estado_id IN (2, 3);

INSERT INTO cambios_estado (ticket_id, estado_anterior_id, estado_nuevo_id, fecha_cambio, motivo)
SELECT id, 2, 3, fecha_cierre, 'Solicitud atendida y resuelta; el usuario confirmó la solución.'
FROM tickets WHERE id > 12 AND estado_id = 3;

INSERT INTO comentarios (ticket_id, texto, fecha_registro)
SELECT id, 'Se realizaron las comprobaciones iniciales con el usuario.', fecha_creacion + INTERVAL 2 HOUR
FROM tickets WHERE id > 12 AND estado_id = 2;

-- Dejar los AUTO_INCREMENT después de los ids de muestra
ALTER TABLE tickets   AUTO_INCREMENT = 100;
ALTER TABLE categorias AUTO_INCREMENT = 10;
ALTER TABLE tecnicos  AUTO_INCREMENT = 10;
ALTER TABLE estados   AUTO_INCREMENT = 10;

-- =====================================================================
-- CONSULTAS DE VERIFICACIÓN (opcionales)
-- =====================================================================
-- Valores esperados con los datos de muestra:
--   48 tickets: 16 Abierto, 16 En proceso, 16 Cerrado (32 pendientes de resolución y 16 concluidos).
--   51 cambios de estado, 19 comentarios, 5 categorías, 6 técnicos (1 inactivo).
--   Sin asignar: 14 tickets. Ana Morales 9, Luis Pérez 7, Carlos Gómez (id 3) 7,
--   Carlos Gómez (id 4) 8, María Rojas (inactiva) 3. Sofía Castillo: 0.
--   Tickets eliminables según la regla de conservación (sin cambios ni comentarios): 15 en total,
--   los ids 1, 8 y 11 y los 12 abiertos del lote (15, 18, 21, ..., 48). Los demás no se pueden eliminar.
-- Cantidades por estado (deben coincidir con la aplicación):
--   SELECT e.nombre, COUNT(t.id) FROM estados e LEFT JOIN tickets t ON t.estado_id = e.id GROUP BY e.id, e.nombre;
-- Coherencia: el estado actual debe ser el del último cambio (debe devolver 0 filas, salvo tickets sin cambios):
--   SELECT t.id FROM tickets t
--   JOIN cambios_estado c ON c.ticket_id = t.id
--   WHERE c.id = (SELECT MAX(c2.id) FROM cambios_estado c2 WHERE c2.ticket_id = t.id)
--     AND c.estado_nuevo_id <> t.estado_id;
