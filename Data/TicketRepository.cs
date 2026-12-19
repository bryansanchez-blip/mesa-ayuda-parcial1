using MesaDeAyuda.Models;
using MySqlConnector;

namespace MesaDeAyuda.Data;

/// <summary>
/// Acceso a datos con ADO.NET. Todos los comandos usan parámetros (@nombre), nunca concatenan valores.
/// Las operaciones que tocan varias tablas (cambio de estado + historial) se ejecutan en UNA transacción.
/// </summary>
public class TicketRepository
{
    private const string SelectTickets =
        @"SELECT t.id, t.titulo, t.descripcion, t.categoria_id, c.nombre, t.prioridad,
                 t.estado_id, e.nombre, e.es_final,
                 t.tecnico_id, te.nombre, te.activo,
                 t.fecha_creacion, t.fecha_cierre
          FROM tickets t
          INNER JOIN categorias c ON c.id = t.categoria_id
          INNER JOIN estados e ON e.id = t.estado_id
          LEFT JOIN tecnicos te ON te.id = t.tecnico_id";

    private readonly string? _cadenaConexion;

    public TicketRepository(IConfiguration configuracion)
    {
        _cadenaConexion = configuracion.GetConnectionString("MesaAyuda");
    }

    private async Task<MySqlConnection> AbrirConexionAsync()
    {
        if (string.IsNullOrWhiteSpace(_cadenaConexion))
            throw new InvalidOperationException("Falta la cadena de conexión 'MesaAyuda'.");
        var conexion = new MySqlConnection(_cadenaConexion);
        await conexion.OpenAsync();
        return conexion;
    }

    private static object Valor(int? valor) => valor.HasValue ? (object)valor.Value : DBNull.Value;

    // ------------------------------------------------------------------ Categorías

    public async Task<List<Categoria>> ObtenerCategoriasAsync()
    {
        var lista = new List<Categoria>();
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand("SELECT id, nombre FROM categorias ORDER BY nombre", conexion);
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
            lista.Add(new Categoria(lector.GetInt32(0), lector.GetString(1)));
        return lista;
    }

    public async Task<bool> ExisteCategoriaAsync(int categoriaId)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand("SELECT COUNT(*) FROM categorias WHERE id = @id", conexion);
        comando.Parameters.AddWithValue("@id", categoriaId);
        return Convert.ToInt32(await comando.ExecuteScalarAsync()) > 0;
    }

    /// <summary>¿Ya hay otra categoría con ese nombre? (la comparación ignora mayúsculas y tildes). excluirId = 0 al crear.</summary>
    public async Task<bool> ExisteNombreCategoriaAsync(string nombre, int excluirId)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            "SELECT COUNT(*) FROM categorias WHERE nombre = @nombre AND id <> @excluir", conexion);
        comando.Parameters.AddWithValue("@nombre", nombre);
        comando.Parameters.AddWithValue("@excluir", excluirId);
        return Convert.ToInt32(await comando.ExecuteScalarAsync()) > 0;
    }

    public async Task<int> InsertarCategoriaAsync(string nombre)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand("INSERT INTO categorias (nombre) VALUES (@nombre)", conexion);
        comando.Parameters.AddWithValue("@nombre", nombre);
        await comando.ExecuteNonQueryAsync();
        return (int)comando.LastInsertedId;
    }

    /// <summary>Renombra la categoría. Los tickets no se tocan: solo guardan su id.</summary>
    public async Task<int> ActualizarCategoriaAsync(int id, string nombre)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand("UPDATE categorias SET nombre = @nombre WHERE id = @id", conexion);
        comando.Parameters.AddWithValue("@nombre", nombre);
        comando.Parameters.AddWithValue("@id", id);
        return await comando.ExecuteNonQueryAsync();
    }

    // ------------------------------------------------------------------ Estados

    public async Task<List<Estado>> ObtenerEstadosAsync()
    {
        var lista = new List<Estado>();
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            "SELECT id, nombre, es_inicial, es_final, es_reapertura FROM estados ORDER BY id", conexion);
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
            lista.Add(new Estado(lector.GetInt32(0), lector.GetString(1),
                lector.GetBoolean(2), lector.GetBoolean(3), lector.GetBoolean(4)));
        return lista;
    }

    // ------------------------------------------------------------------ Técnicos

    public async Task<List<Tecnico>> ObtenerTecnicosAsync(bool soloActivos)
    {
        var lista = new List<Tecnico>();
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            @"SELECT id, nombre, especialidad, activo FROM tecnicos
              WHERE (@soloActivos = 0 OR activo = 1)
              ORDER BY nombre, id", conexion);
        comando.Parameters.AddWithValue("@soloActivos", soloActivos ? 1 : 0);
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
            lista.Add(new Tecnico(lector.GetInt32(0), lector.GetString(1), lector.GetString(2), lector.GetBoolean(3)));
        return lista;
    }

    public async Task<Tecnico?> ObtenerTecnicoAsync(int id)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            "SELECT id, nombre, especialidad, activo FROM tecnicos WHERE id = @id", conexion);
        comando.Parameters.AddWithValue("@id", id);
        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync()
            ? new Tecnico(lector.GetInt32(0), lector.GetString(1), lector.GetString(2), lector.GetBoolean(3))
            : null;
    }

    public async Task<int> InsertarTecnicoAsync(string nombre, string especialidad)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            "INSERT INTO tecnicos (nombre, especialidad, activo) VALUES (@nombre, @especialidad, 1)", conexion);
        comando.Parameters.AddWithValue("@nombre", nombre);
        comando.Parameters.AddWithValue("@especialidad", especialidad);
        await comando.ExecuteNonQueryAsync();
        return (int)comando.LastInsertedId;
    }

    public async Task<int> ActualizarTecnicoAsync(int id, string nombre, string especialidad)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            "UPDATE tecnicos SET nombre = @nombre, especialidad = @especialidad WHERE id = @id", conexion);
        comando.Parameters.AddWithValue("@nombre", nombre);
        comando.Parameters.AddWithValue("@especialidad", especialidad);
        comando.Parameters.AddWithValue("@id", id);
        return await comando.ExecuteNonQueryAsync();
    }

    public async Task<int> CambiarActivoTecnicoAsync(int id, bool activo)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand("UPDATE tecnicos SET activo = @activo WHERE id = @id", conexion);
        comando.Parameters.AddWithValue("@activo", activo ? 1 : 0);
        comando.Parameters.AddWithValue("@id", id);
        return await comando.ExecuteNonQueryAsync();
    }

    // ------------------------------------------------------------------ Tickets: consultas

    /// <summary>Lista tickets; cada filtro en null significa "sin filtrar por eso".</summary>
    public async Task<List<Ticket>> ListarAsync(int? estadoId, int? categoriaId, int? tecnicoId)
    {
        var lista = new List<Ticket>();
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            SelectTickets + @" WHERE (@estadoId IS NULL OR t.estado_id = @estadoId)
                               AND (@categoriaId IS NULL OR t.categoria_id = @categoriaId)
                               AND (@tecnicoId IS NULL OR t.tecnico_id = @tecnicoId)
                               ORDER BY t.id", conexion);
        comando.Parameters.AddWithValue("@estadoId", Valor(estadoId));
        comando.Parameters.AddWithValue("@categoriaId", Valor(categoriaId));
        comando.Parameters.AddWithValue("@tecnicoId", Valor(tecnicoId));
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
            lista.Add(Mapear(lector));
        return lista;
    }

    public async Task<Ticket?> ObtenerPorIdAsync(int id)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(SelectTickets + " WHERE t.id = @id", conexion);
        comando.Parameters.AddWithValue("@id", id);
        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? Mapear(lector) : null;
    }

    /// <summary>Cantidades del conjunto completo: total, por estado, pendientes y concluidos.</summary>
    public async Task<ConteoTickets> ContarAsync()
    {
        var porEstado = new List<ConteoEstado>();
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            @"SELECT e.nombre, e.es_final, COUNT(t.id)
              FROM estados e
              LEFT JOIN tickets t ON t.estado_id = e.id
              GROUP BY e.id, e.nombre, e.es_final
              ORDER BY e.id", conexion);
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
            porEstado.Add(new ConteoEstado(lector.GetString(0), lector.GetBoolean(1),
                Convert.ToInt32(lector.GetValue(2))));

        int total = porEstado.Sum(e => e.Cantidad);
        int concluidos = porEstado.Where(e => e.EsFinal).Sum(e => e.Cantidad);
        return new ConteoTickets(total, total - concluidos, concluidos, porEstado);
    }

    public async Task<List<CambioEstado>> ObtenerCambiosAsync(int ticketId)
    {
        var lista = new List<CambioEstado>();
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            @"SELECT c.id, ea.nombre, en.nombre, c.fecha_cambio, c.motivo
              FROM cambios_estado c
              INNER JOIN estados ea ON ea.id = c.estado_anterior_id
              INNER JOIN estados en ON en.id = c.estado_nuevo_id
              WHERE c.ticket_id = @id
              ORDER BY c.fecha_cambio, c.id", conexion);
        comando.Parameters.AddWithValue("@id", ticketId);
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
            lista.Add(new CambioEstado(lector.GetInt32(0), lector.GetString(1), lector.GetString(2),
                lector.GetDateTime(3), lector.GetString(4)));
        return lista;
    }

    public async Task<List<Comentario>> ObtenerComentariosAsync(int ticketId)
    {
        var lista = new List<Comentario>();
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            @"SELECT id, texto, fecha_registro FROM comentarios
              WHERE ticket_id = @id ORDER BY fecha_registro, id", conexion);
        comando.Parameters.AddWithValue("@id", ticketId);
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
            lista.Add(new Comentario(lector.GetInt32(0), lector.GetString(1), lector.GetDateTime(2)));
        return lista;
    }

    /// <summary>Cuántos cambios de estado y comentarios tiene el ticket (para decidir si puede eliminarse).</summary>
    public async Task<(int Cambios, int Comentarios)> ContarSeguimientoAsync(int ticketId)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            @"SELECT (SELECT COUNT(*) FROM cambios_estado WHERE ticket_id = @id),
                     (SELECT COUNT(*) FROM comentarios WHERE ticket_id = @id)", conexion);
        comando.Parameters.AddWithValue("@id", ticketId);
        await using var lector = await comando.ExecuteReaderAsync();
        await lector.ReadAsync();
        return (Convert.ToInt32(lector.GetValue(0)), Convert.ToInt32(lector.GetValue(1)));
    }

    // ------------------------------------------------------------------ Tickets: escritura

    /// <summary>Inserta el ticket (fecha de creación asignada por la aplicación) y devuelve su identificador.</summary>
    public async Task<int> InsertarAsync(Ticket ticket)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            @"INSERT INTO tickets (titulo, descripcion, categoria_id, prioridad, estado_id, fecha_creacion)
              VALUES (@titulo, @descripcion, @categoriaId, @prioridad, @estadoId, @fechaCreacion)", conexion);
        comando.Parameters.AddWithValue("@titulo", ticket.Titulo);
        comando.Parameters.AddWithValue("@descripcion", ticket.Descripcion);
        comando.Parameters.AddWithValue("@categoriaId", ticket.CategoriaId);
        comando.Parameters.AddWithValue("@prioridad", ticket.Prioridad);
        comando.Parameters.AddWithValue("@estadoId", ticket.EstadoId);
        comando.Parameters.AddWithValue("@fechaCreacion", ticket.FechaCreacion);
        await comando.ExecuteNonQueryAsync();
        return (int)comando.LastInsertedId;
    }

    /// <summary>
    /// Actualiza título, descripción, categoría y prioridad de UN ticket pendiente de resolución.
    /// Devuelve las filas afectadas (0 = ya no existe o está cerrado).
    /// </summary>
    public async Task<int> ActualizarDatosAsync(Ticket ticket)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            @"UPDATE tickets
              SET titulo = @titulo, descripcion = @descripcion, categoria_id = @categoriaId, prioridad = @prioridad
              WHERE id = @id
                AND estado_id IN (SELECT id FROM estados WHERE es_final = 0)", conexion);
        comando.Parameters.AddWithValue("@titulo", ticket.Titulo);
        comando.Parameters.AddWithValue("@descripcion", ticket.Descripcion);
        comando.Parameters.AddWithValue("@categoriaId", ticket.CategoriaId);
        comando.Parameters.AddWithValue("@prioridad", ticket.Prioridad);
        comando.Parameters.AddWithValue("@id", ticket.Id);
        return await comando.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Asigna, cambia o retira (tecnicoId = null) el responsable de un ticket pendiente.
    /// La propia sentencia exige que el técnico exista y esté activo. Devuelve las filas afectadas.
    /// </summary>
    public async Task<int> AsignarTecnicoAsync(int ticketId, int? tecnicoId)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            @"UPDATE tickets
              SET tecnico_id = @tecnicoId
              WHERE id = @id
                AND estado_id IN (SELECT id FROM estados WHERE es_final = 0)
                AND (@tecnicoId IS NULL OR EXISTS (SELECT 1 FROM tecnicos WHERE id = @tecnicoId AND activo = 1))",
            conexion);
        comando.Parameters.AddWithValue("@tecnicoId", Valor(tecnicoId));
        comando.Parameters.AddWithValue("@id", ticketId);
        return await comando.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Cambia el estado y registra el cambio en el historial dentro de UNA transacción:
    /// o se guardan las dos cosas o no se guarda ninguna. El UPDATE solo actúa si el ticket sigue
    /// en el estado que se leyó (evita pisar un cambio hecho mientras tanto); al cerrar exige además
    /// un responsable activo. Devuelve 0 (sin guardar nada) si alguna condición ya no se cumple.
    /// </summary>
    public async Task<int> CambiarEstadoAsync(int ticketId, int estadoAnteriorId, int estadoNuevoId,
        string motivo, DateTime ahora, bool esCierre, bool liberarResponsable)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var transaccion = await conexion.BeginTransactionAsync();

        string sql = @"UPDATE tickets
                       SET estado_id = @nuevo,
                           fecha_cierre = @fechaCierre,
                           tecnico_id = CASE WHEN @liberar = 1 THEN NULL ELSE tecnico_id END
                       WHERE id = @id AND estado_id = @anterior";
        if (esCierre)
            sql += " AND tecnico_id IN (SELECT id FROM tecnicos WHERE activo = 1)";

        await using (var actualizar = new MySqlCommand(sql, conexion, transaccion))
        {
            actualizar.Parameters.AddWithValue("@nuevo", estadoNuevoId);
            actualizar.Parameters.AddWithValue("@fechaCierre", esCierre ? (object)ahora : DBNull.Value);
            actualizar.Parameters.AddWithValue("@liberar", liberarResponsable ? 1 : 0);
            actualizar.Parameters.AddWithValue("@id", ticketId);
            actualizar.Parameters.AddWithValue("@anterior", estadoAnteriorId);
            if (await actualizar.ExecuteNonQueryAsync() == 0)
                return 0; // al salir sin Commit, la transacción se revierte sola
        }

        await using (var historial = new MySqlCommand(
            @"INSERT INTO cambios_estado (ticket_id, estado_anterior_id, estado_nuevo_id, fecha_cambio, motivo)
              VALUES (@ticketId, @anterior, @nuevo, @fecha, @motivo)", conexion, transaccion))
        {
            historial.Parameters.AddWithValue("@ticketId", ticketId);
            historial.Parameters.AddWithValue("@anterior", estadoAnteriorId);
            historial.Parameters.AddWithValue("@nuevo", estadoNuevoId);
            historial.Parameters.AddWithValue("@fecha", ahora);
            historial.Parameters.AddWithValue("@motivo", motivo);
            await historial.ExecuteNonQueryAsync();
        }

        await transaccion.CommitAsync();
        return 1;
    }

    public async Task<int> InsertarComentarioAsync(int ticketId, string texto, DateTime fecha)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            "INSERT INTO comentarios (ticket_id, texto, fecha_registro) VALUES (@ticketId, @texto, @fecha)", conexion);
        comando.Parameters.AddWithValue("@ticketId", ticketId);
        comando.Parameters.AddWithValue("@texto", texto);
        comando.Parameters.AddWithValue("@fecha", fecha);
        await comando.ExecuteNonQueryAsync();
        return (int)comando.LastInsertedId;
    }

    /// <summary>Elimina el ticket solo si no tiene cambios de estado ni comentarios. Devuelve las filas afectadas.</summary>
    public async Task<int> EliminarAsync(int id)
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            @"DELETE FROM tickets
              WHERE id = @id
                AND NOT EXISTS (SELECT 1 FROM cambios_estado WHERE ticket_id = @id)
                AND NOT EXISTS (SELECT 1 FROM comentarios WHERE ticket_id = @id)", conexion);
        comando.Parameters.AddWithValue("@id", id);
        return await comando.ExecuteNonQueryAsync();
    }

    // ------------------------------------------------------------------ Reportes
    // Todos los reportes se calculan en la base con consultas parametrizadas sobre los datos guardados.

    private static object Valor(DateTime? valor) => valor.HasValue ? (object)valor.Value : DBNull.Value;
    private static object Valor(string? valor) => valor is null ? DBNull.Value : (object)valor;

    /// <summary>
    /// Reporte 1 (resumen): tickets pendientes de resolución por técnico, con desglose por prioridad.
    /// Incluye técnicos sin tickets y una fila final "Sin asignar". Los filtros null no filtran.
    /// </summary>
    public async Task<List<FilaCarga>> ObtenerCargaPorTecnicoAsync(string? prioridad, int? categoriaId)
    {
        var lista = new List<FilaCarga>();
        await using var conexion = await AbrirConexionAsync();

        await using (var comando = new MySqlCommand(
            @"SELECT te.id, te.nombre, te.especialidad, te.activo,
                     COUNT(t.id) AS pendientes,
                     COUNT(CASE WHEN t.prioridad = 'Alta'  THEN 1 END),
                     COUNT(CASE WHEN t.prioridad = 'Media' THEN 1 END),
                     COUNT(CASE WHEN t.prioridad = 'Baja'  THEN 1 END)
              FROM tecnicos te
              LEFT JOIN tickets t ON t.tecnico_id = te.id
                   AND t.estado_id IN (SELECT id FROM estados WHERE es_final = 0)
                   AND (@prioridad IS NULL OR t.prioridad = @prioridad)
                   AND (@categoriaId IS NULL OR t.categoria_id = @categoriaId)
              GROUP BY te.id, te.nombre, te.especialidad, te.activo
              ORDER BY te.activo DESC, pendientes, te.nombre, te.id", conexion))
        {
            comando.Parameters.AddWithValue("@prioridad", Valor(prioridad));
            comando.Parameters.AddWithValue("@categoriaId", Valor(categoriaId));
            await using var lector = await comando.ExecuteReaderAsync();
            while (await lector.ReadAsync())
                lista.Add(new FilaCarga(lector.GetInt32(0), lector.GetString(1), lector.GetString(2),
                    lector.GetBoolean(3), Convert.ToInt32(lector.GetValue(4)), Convert.ToInt32(lector.GetValue(5)),
                    Convert.ToInt32(lector.GetValue(6)), Convert.ToInt32(lector.GetValue(7))));
        }

        await using (var sinAsignar = new MySqlCommand(
            @"SELECT COUNT(t.id),
                     COUNT(CASE WHEN t.prioridad = 'Alta'  THEN 1 END),
                     COUNT(CASE WHEN t.prioridad = 'Media' THEN 1 END),
                     COUNT(CASE WHEN t.prioridad = 'Baja'  THEN 1 END)
              FROM tickets t
              WHERE t.tecnico_id IS NULL
                AND t.estado_id IN (SELECT id FROM estados WHERE es_final = 0)
                AND (@prioridad IS NULL OR t.prioridad = @prioridad)
                AND (@categoriaId IS NULL OR t.categoria_id = @categoriaId)", conexion))
        {
            sinAsignar.Parameters.AddWithValue("@prioridad", Valor(prioridad));
            sinAsignar.Parameters.AddWithValue("@categoriaId", Valor(categoriaId));
            await using var lector = await sinAsignar.ExecuteReaderAsync();
            await lector.ReadAsync();
            lista.Add(new FilaCarga(null, "Sin asignar", "-", null, Convert.ToInt32(lector.GetValue(0)),
                Convert.ToInt32(lector.GetValue(1)), Convert.ToInt32(lector.GetValue(2)), Convert.ToInt32(lector.GetValue(3))));
        }
        return lista;
    }

    /// <summary>Reporte 1 (detalle): los tickets pendientes de resolución que cumplen el filtro, de mayor a menor prioridad.</summary>
    public async Task<List<Ticket>> ObtenerPendientesAsync(string? prioridad, int? categoriaId)
    {
        var lista = new List<Ticket>();
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            SelectTickets + @" WHERE e.es_final = 0
                               AND (@prioridad IS NULL OR t.prioridad = @prioridad)
                               AND (@categoriaId IS NULL OR t.categoria_id = @categoriaId)
                               ORDER BY FIELD(t.prioridad, 'Alta', 'Media', 'Baja'), t.fecha_creacion, t.id", conexion);
        comando.Parameters.AddWithValue("@prioridad", Valor(prioridad));
        comando.Parameters.AddWithValue("@categoriaId", Valor(categoriaId));
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
            lista.Add(Mapear(lector));
        return lista;
    }

    /// <summary>
    /// Reporte 2 (resumen): por categoría, tickets creados en el periodo, pendientes, cerrados, reaperturas
    /// y tiempo promedio de resolución en días (solo tickets con cierre vigente). hastaExclusivo es el día
    /// siguiente al último día incluido. Una reapertura es un cambio cuyo estado anterior es final.
    /// </summary>
    public async Task<List<FilaCategoria>> ObtenerResolucionPorCategoriaAsync(DateTime? desde, DateTime? hastaExclusivo, int? categoriaId)
    {
        var lista = new List<FilaCategoria>();
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            @"SELECT c.id, c.nombre,
                     COUNT(t.id) AS creados,
                     COUNT(CASE WHEN e.es_final = 0 THEN 1 END) AS pendientes,
                     COUNT(CASE WHEN e.es_final = 1 THEN 1 END) AS cerrados,
                     COALESCE(SUM(r.reaperturas), 0) AS reaperturas,
                     AVG(CASE WHEN t.fecha_cierre IS NOT NULL
                              THEN TIMESTAMPDIFF(MINUTE, t.fecha_creacion, t.fecha_cierre) END) / 1440 AS dias_promedio
              FROM categorias c
              LEFT JOIN tickets t ON t.categoria_id = c.id
                   AND (@desde IS NULL OR t.fecha_creacion >= @desde)
                   AND (@hasta IS NULL OR t.fecha_creacion < @hasta)
              LEFT JOIN estados e ON e.id = t.estado_id
              LEFT JOIN (SELECT x.ticket_id, COUNT(*) AS reaperturas
                         FROM cambios_estado x
                         INNER JOIN estados ea ON ea.id = x.estado_anterior_id
                         WHERE ea.es_final = 1
                         GROUP BY x.ticket_id) r ON r.ticket_id = t.id
              WHERE (@categoriaId IS NULL OR c.id = @categoriaId)
              GROUP BY c.id, c.nombre
              ORDER BY creados DESC, c.nombre", conexion);
        comando.Parameters.AddWithValue("@desde", Valor(desde));
        comando.Parameters.AddWithValue("@hasta", Valor(hastaExclusivo));
        comando.Parameters.AddWithValue("@categoriaId", Valor(categoriaId));
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
            lista.Add(new FilaCategoria(lector.GetInt32(0), lector.GetString(1),
                Convert.ToInt32(lector.GetValue(2)), Convert.ToInt32(lector.GetValue(3)),
                Convert.ToInt32(lector.GetValue(4)), Convert.ToInt32(lector.GetValue(5)),
                lector.IsDBNull(6) ? null : Convert.ToDouble(lector.GetValue(6))));
        return lista;
    }

    /// <summary>Reporte 2 (detalle): los tickets creados en el periodo, con su cantidad de reaperturas.</summary>
    public async Task<List<FilaTicketReporte>> ObtenerTicketsDelPeriodoAsync(DateTime? desde, DateTime? hastaExclusivo, int? categoriaId)
    {
        var lista = new List<FilaTicketReporte>();
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(
            @"SELECT t.id, t.titulo, c.nombre, t.prioridad, e.nombre, t.fecha_creacion, t.fecha_cierre,
                     (SELECT COUNT(*) FROM cambios_estado x
                      INNER JOIN estados ea ON ea.id = x.estado_anterior_id
                      WHERE x.ticket_id = t.id AND ea.es_final = 1) AS reaperturas
              FROM tickets t
              INNER JOIN categorias c ON c.id = t.categoria_id
              INNER JOIN estados e ON e.id = t.estado_id
              WHERE (@desde IS NULL OR t.fecha_creacion >= @desde)
                AND (@hasta IS NULL OR t.fecha_creacion < @hasta)
                AND (@categoriaId IS NULL OR t.categoria_id = @categoriaId)
              ORDER BY t.fecha_creacion, t.id", conexion);
        comando.Parameters.AddWithValue("@desde", Valor(desde));
        comando.Parameters.AddWithValue("@hasta", Valor(hastaExclusivo));
        comando.Parameters.AddWithValue("@categoriaId", Valor(categoriaId));
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
            lista.Add(new FilaTicketReporte(lector.GetInt32(0), lector.GetString(1), lector.GetString(2),
                lector.GetString(3), lector.GetString(4), lector.GetDateTime(5),
                lector.IsDBNull(6) ? null : lector.GetDateTime(6), Convert.ToInt32(lector.GetValue(7))));
        return lista;
    }


    private static Ticket Mapear(MySqlDataReader lector)
    {
        return Ticket.Reconstruir(
            id: lector.GetInt32(0),
            titulo: lector.GetString(1),
            descripcion: lector.GetString(2),
            categoriaId: lector.GetInt32(3),
            categoriaNombre: lector.GetString(4),
            prioridad: lector.GetString(5),
            estadoId: lector.GetInt32(6),
            estadoNombre: lector.GetString(7),
            estadoEsFinal: lector.GetBoolean(8),
            tecnicoId: lector.IsDBNull(9) ? null : lector.GetInt32(9),
            tecnicoNombre: lector.IsDBNull(10) ? null : lector.GetString(10),
            tecnicoActivo: !lector.IsDBNull(11) && lector.GetBoolean(11),
            fechaCreacion: lector.GetDateTime(12),
            fechaCierre: lector.IsDBNull(13) ? null : lector.GetDateTime(13));
    }
}
