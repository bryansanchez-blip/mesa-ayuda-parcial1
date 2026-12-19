using MesaDeAyuda.Data;
using MesaDeAyuda.Models;

namespace MesaDeAyuda.Services;

/// <summary>
/// Lógica de la aplicación: coordina el modelo (reglas) y el repositorio (base de datos),
/// y traduce excepciones a un Resultado que la interfaz puede mostrar.
/// Las reglas se validan AQUÍ (al procesar la operación), no solo en la interfaz.
/// </summary>
public class TicketService
{
    private const string MensajeFallo =
        "No se pudo completar la operación por un problema con la base de datos. Intente de nuevo y, si persiste, revise la conexión.";
    private const int LongitudMaximaComentario = 1000;
    private const int LongitudMaximaCategoria = 50;
    private const int LongitudMaximaNombreTecnico = 80;
    private const int LongitudMaximaEspecialidad = 60;

    private readonly TicketRepository _repositorio;
    private readonly ILogger<TicketService> _log;

    public TicketService(TicketRepository repositorio, ILogger<TicketService> log)
    {
        _repositorio = repositorio;
        _log = log;
    }

    // ================================================================== Consultas

    public Task<Resultado<List<Categoria>>> ObtenerCategoriasAsync() =>
        EjecutarConValorAsync(async () => Resultado<List<Categoria>>.Correcto(await _repositorio.ObtenerCategoriasAsync()));

    public Task<Resultado<List<Estado>>> ObtenerEstadosAsync() =>
        EjecutarConValorAsync(async () => Resultado<List<Estado>>.Correcto(await _repositorio.ObtenerEstadosAsync()));

    public Task<Resultado<List<Tecnico>>> ObtenerTecnicosAsync(bool soloActivos = false) =>
        EjecutarConValorAsync(async () => Resultado<List<Tecnico>>.Correcto(await _repositorio.ObtenerTecnicosAsync(soloActivos)));

    public Task<Resultado<List<Ticket>>> ListarAsync(int? estadoId, int? categoriaId, int? tecnicoId) =>
        EjecutarConValorAsync(async () => Resultado<List<Ticket>>.Correcto(await _repositorio.ListarAsync(estadoId, categoriaId, tecnicoId)));

    public Task<Resultado<ConteoTickets>> ContarAsync() =>
        EjecutarConValorAsync(async () => Resultado<ConteoTickets>.Correcto(await _repositorio.ContarAsync()));

    public Task<Resultado<Ticket>> ObtenerAsync(int id) =>
        EjecutarConValorAsync(async () =>
        {
            Ticket? ticket = await _repositorio.ObtenerPorIdAsync(id);
            return ticket is null
                ? Resultado<Ticket>.Rechazado("El ticket seleccionado ya no existe.")
                : Resultado<Ticket>.Correcto(ticket);
        });

    public Task<Resultado<List<CambioEstado>>> ObtenerCambiosAsync(int ticketId) =>
        EjecutarConValorAsync(async () => Resultado<List<CambioEstado>>.Correcto(await _repositorio.ObtenerCambiosAsync(ticketId)));

    public Task<Resultado<List<Comentario>>> ObtenerComentariosAsync(int ticketId) =>
        EjecutarConValorAsync(async () => Resultado<List<Comentario>>.Correcto(await _repositorio.ObtenerComentariosAsync(ticketId)));

    // ================================================================== Tickets

    public Task<Resultado> CrearAsync(string? titulo, string? descripcion, int categoriaId, string? prioridad) =>
        EjecutarAsync(async () =>
        {
            var estados = await _repositorio.ObtenerEstadosAsync();
            Estado inicial = estados.FirstOrDefault(e => e.EsInicial)
                ?? throw new InvalidOperationException("La base de datos no define un estado inicial.");

            var ticket = new Ticket(titulo, descripcion, categoriaId, prioridad, inicial, DateTime.Now); // valida las reglas
            if (!await _repositorio.ExisteCategoriaAsync(categoriaId))
                return Resultado.Invalido("La categoría seleccionada no existe.");
            int id = await _repositorio.InsertarAsync(ticket);
            return Resultado.Ok($"Ticket #{id} registrado con estado {inicial.Nombre}.");
        });

    public Task<Resultado> EditarAsync(int id, string? titulo, string? descripcion, int categoriaId, string? prioridad) =>
        EjecutarAsync(async () =>
        {
            Ticket? ticket = await _repositorio.ObtenerPorIdAsync(id);
            if (ticket is null)
                return Resultado.Invalido("El ticket ya no existe.");
            ticket.Editar(titulo, descripcion, categoriaId, prioridad); // lanza si es inválido o está cerrado
            if (!await _repositorio.ExisteCategoriaAsync(categoriaId))
                return Resultado.Invalido("La categoría seleccionada no existe.");
            int filas = await _repositorio.ActualizarDatosAsync(ticket);
            return filas > 0
                ? Resultado.Ok($"Ticket #{id} actualizado.")
                : Resultado.Invalido("El ticket ya no existe o fue cerrado mientras lo editaba.");
        });

    /// <summary>Asigna, cambia o retira (tecnicoId = null) el responsable de un ticket.</summary>
    public Task<Resultado> AsignarAsync(int ticketId, int? tecnicoId) =>
        EjecutarAsync(async () =>
        {
            Ticket? ticket = await _repositorio.ObtenerPorIdAsync(ticketId);
            if (ticket is null)
                return Resultado.Invalido("El ticket ya no existe.");

            Tecnico? tecnico = null;
            if (tecnicoId is not null)
            {
                tecnico = await _repositorio.ObtenerTecnicoAsync(tecnicoId.Value);
                if (tecnico is null)
                    return Resultado.Invalido("El técnico seleccionado ya no existe.");
            }

            ticket.ValidarAsignacion(tecnico); // lanza si está cerrado o el técnico está inactivo

            if (tecnico is null && !ticket.TieneResponsable)
                return Resultado.Invalido("El ticket ya está sin asignar; no se realizó ningún cambio.");
            if (tecnico is not null && ticket.TecnicoId == tecnico.Id)
                return Resultado.Invalido($"El ticket ya está asignado a {tecnico.Nombre}; no se realizó ningún cambio.");

            int filas = await _repositorio.AsignarTecnicoAsync(ticketId, tecnicoId);
            if (filas == 0)
                return Resultado.Invalido("No se pudo asignar: el ticket cambió de estado o el técnico ya no está activo.");

            return tecnico is null
                ? Resultado.Ok($"Se retiró el responsable del ticket #{ticketId}; ahora está sin asignar.")
                : Resultado.Ok($"Ticket #{ticketId} asignado a {tecnico.Nombre}.");
        });

    /// <summary>Cambia el ticket a cualquier estado permitido, con un motivo obligatorio.</summary>
    public Task<Resultado> CambiarEstadoAsync(int ticketId, int estadoNuevoId, string? motivo) =>
        AplicarCambioAsync(ticketId, estados => estados.FirstOrDefault(e => e.Id == estadoNuevoId), motivo);

    /// <summary>Cierra el ticket: la explicación de la resolución es el motivo del cambio al estado final.</summary>
    public Task<Resultado> CerrarAsync(int ticketId, string? resolucion) =>
        AplicarCambioAsync(ticketId, estados => estados.FirstOrDefault(e => e.EsFinal), resolucion);

    /// <summary>Reabre un ticket cerrado en el estado de reapertura, con motivo obligatorio.</summary>
    public Task<Resultado> ReabrirAsync(int ticketId, string? motivo) =>
        AplicarCambioAsync(ticketId, estados => estados.FirstOrDefault(e => e.EsReapertura), motivo);

    private Task<Resultado> AplicarCambioAsync(int ticketId, Func<List<Estado>, Estado?> elegirEstado, string? motivo) =>
        EjecutarAsync(async () =>
        {
            Ticket? ticket = await _repositorio.ObtenerPorIdAsync(ticketId);
            if (ticket is null)
                return Resultado.Invalido("El ticket ya no existe.");

            Estado? nuevo = elegirEstado(await _repositorio.ObtenerEstadosAsync());
            if (nuevo is null)
                return Resultado.Invalido("El estado seleccionado no está permitido.");

            DateTime ahora = DateTime.Now;
            TipoCambio tipo = ticket.ValidarCambioEstado(nuevo, motivo, ahora); // lanza si no está permitido

            // Reapertura: se conserva el responsable si sigue activo; si está inactivo, el ticket queda sin asignar.
            bool liberar = tipo == TipoCambio.Reapertura && ticket.TieneResponsable && !ticket.TecnicoActivo;

            int filas = await _repositorio.CambiarEstadoAsync(
                ticket.Id, ticket.EstadoId, nuevo.Id, motivo!.Trim(), ahora, tipo == TipoCambio.Cierre, liberar);
            if (filas == 0)
                return Resultado.Invalido(
                    "No se pudo cambiar el estado: el ticket cambió mientras se procesaba la operación. Revise el detalle e intente de nuevo.");

            return tipo switch
            {
                TipoCambio.Cierre => Resultado.Ok($"Ticket #{ticketId} cerrado."),
                TipoCambio.Reapertura => Resultado.Ok(
                    $"Ticket #{ticketId} reabierto en estado {nuevo.Nombre}." +
                    (liberar ? " Su responsable anterior estaba inactivo, por lo que el ticket quedó sin asignar." : "")),
                _ => Resultado.Ok($"Ticket #{ticketId}: estado cambiado de {ticket.EstadoNombre} a {nuevo.Nombre}.")
            };
        });

    public Task<Resultado> AgregarComentarioAsync(int ticketId, string? texto) =>
        EjecutarAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(texto))
                return Resultado.Invalido("El comentario no puede estar vacío.");
            if (texto.Trim().Length > LongitudMaximaComentario)
                return Resultado.Invalido($"El comentario no puede superar {LongitudMaximaComentario} caracteres.");

            Ticket? ticket = await _repositorio.ObtenerPorIdAsync(ticketId);
            if (ticket is null)
                return Resultado.Invalido("El ticket ya no existe.");

            // Se permite comentar tickets cerrados; comentar nunca cambia el estado.
            await _repositorio.InsertarComentarioAsync(ticketId, texto.Trim(), DateTime.Now);
            return Resultado.Ok("Comentario registrado.");
        });

    public Task<Resultado> EliminarAsync(int id) =>
        EjecutarAsync(async () =>
        {
            Ticket? ticket = await _repositorio.ObtenerPorIdAsync(id);
            if (ticket is null)
                return Resultado.Invalido("El ticket ya no existe.");

            var (cambios, comentarios) = await _repositorio.ContarSeguimientoAsync(id);
            if (cambios > 0 || comentarios > 0)
                return Resultado.Invalido(
                    $"El ticket #{id} no se puede eliminar: tiene {cambios} cambio(s) de estado y {comentarios} comentario(s). " +
                    "Se conserva para mantener su seguimiento.");

            int filas = await _repositorio.EliminarAsync(id); // la sentencia repite la condición
            return filas > 0
                ? Resultado.Ok($"Ticket #{id} eliminado.")
                : Resultado.Invalido("No se eliminó: el ticket ya no existe o recibió seguimiento mientras tanto.");
        });

    // ================================================================== Categorías

    public Task<Resultado> CrearCategoriaAsync(string? nombre) =>
        EjecutarAsync(async () =>
        {
            string? error = ValidarNombreCategoria(nombre);
            if (error is not null) return Resultado.Invalido(error);
            string limpio = nombre!.Trim();
            if (await _repositorio.ExisteNombreCategoriaAsync(limpio, 0))
                return Resultado.Invalido($"Ya existe una categoría llamada '{limpio}'.");
            await _repositorio.InsertarCategoriaAsync(limpio);
            return Resultado.Ok($"Categoría '{limpio}' registrada.");
        });

    /// <summary>Renombra la categoría; los tickets la siguen usando y muestran el nombre nuevo.</summary>
    public Task<Resultado> RenombrarCategoriaAsync(int id, string? nombre) =>
        EjecutarAsync(async () =>
        {
            string? error = ValidarNombreCategoria(nombre);
            if (error is not null) return Resultado.Invalido(error);
            string limpio = nombre!.Trim();
            if (!await _repositorio.ExisteCategoriaAsync(id))
                return Resultado.Invalido("La categoría ya no existe.");
            if (await _repositorio.ExisteNombreCategoriaAsync(limpio, id))
                return Resultado.Invalido($"Ya existe otra categoría llamada '{limpio}'.");
            await _repositorio.ActualizarCategoriaAsync(id, limpio);
            return Resultado.Ok($"Categoría actualizada a '{limpio}'.");
        });

    private static string? ValidarNombreCategoria(string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return "El nombre de la categoría no puede estar vacío.";
        if (nombre.Trim().Length > LongitudMaximaCategoria)
            return $"El nombre de la categoría no puede superar {LongitudMaximaCategoria} caracteres.";
        return null;
    }

    // ================================================================== Técnicos

    public Task<Resultado> CrearTecnicoAsync(string? nombre, string? especialidad) =>
        EjecutarAsync(async () =>
        {
            string? error = ValidarTecnico(nombre, especialidad);
            if (error is not null) return Resultado.Invalido(error);
            await _repositorio.InsertarTecnicoAsync(nombre!.Trim(), especialidad!.Trim());
            return Resultado.Ok($"Técnico {nombre.Trim()} registrado como activo.");
        });

    public Task<Resultado> ActualizarTecnicoAsync(int id, string? nombre, string? especialidad) =>
        EjecutarAsync(async () =>
        {
            string? error = ValidarTecnico(nombre, especialidad);
            if (error is not null) return Resultado.Invalido(error);
            if (await _repositorio.ObtenerTecnicoAsync(id) is null)
                return Resultado.Invalido("El técnico ya no existe.");
            await _repositorio.ActualizarTecnicoAsync(id, nombre!.Trim(), especialidad!.Trim());
            return Resultado.Ok("Técnico actualizado. Sus tickets mostrarán el nombre nuevo.");
        });

    /// <summary>Activa o desactiva un técnico. Al desactivarlo conserva sus tickets, pero no recibe nuevos.</summary>
    public Task<Resultado> CambiarActivoTecnicoAsync(int id, bool activo) =>
        EjecutarAsync(async () =>
        {
            Tecnico? tecnico = await _repositorio.ObtenerTecnicoAsync(id);
            if (tecnico is null)
                return Resultado.Invalido("El técnico ya no existe.");
            if (tecnico.Activo == activo)
                return Resultado.Invalido($"{tecnico.Nombre} ya está {(activo ? "activo" : "inactivo")}; no se realizó ningún cambio.");
            await _repositorio.CambiarActivoTecnicoAsync(id, activo);
            return Resultado.Ok(activo
                ? $"{tecnico.Nombre} está activo y puede recibir asignaciones."
                : $"{tecnico.Nombre} está inactivo: conserva los tickets que ya tenía, pero no recibirá nuevas asignaciones.");
        });

    private static string? ValidarTecnico(string? nombre, string? especialidad)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return "El nombre del técnico no puede estar vacío.";
        if (nombre.Trim().Length > LongitudMaximaNombreTecnico)
            return $"El nombre no puede superar {LongitudMaximaNombreTecnico} caracteres.";
        if (string.IsNullOrWhiteSpace(especialidad)) return "La especialidad no puede estar vacía.";
        if (especialidad.Trim().Length > LongitudMaximaEspecialidad)
            return $"La especialidad no puede superar {LongitudMaximaEspecialidad} caracteres.";
        return null;
    }

    // ================================================================== Reportes

    /// <summary>Reporte 1: carga de trabajo (tickets pendientes) por técnico, filtrable por prioridad y categoría.</summary>
    public Task<Resultado<InformeCarga>> GenerarReporteCargaAsync(string? prioridad, int? categoriaId) =>
        EjecutarConValorAsync(async () =>
        {
            string? prioridadValida = null;
            if (!string.IsNullOrWhiteSpace(prioridad))
            {
                prioridadValida = Ticket.PrioridadesPermitidas
                    .FirstOrDefault(p => p.Equals(prioridad.Trim(), StringComparison.OrdinalIgnoreCase));
                if (prioridadValida is null)
                    return Resultado<InformeCarga>.Rechazado("Prioridad no permitida. Debe ser: Baja, Media o Alta.");
            }

            var filas = await _repositorio.ObtenerCargaPorTecnicoAsync(prioridadValida, categoriaId);
            var detalle = await _repositorio.ObtenerPendientesAsync(prioridadValida, categoriaId);
            return Resultado<InformeCarga>.Correcto(new InformeCarga(filas, detalle));
        });

    /// <summary>Reporte 2: tickets, cierres y reaperturas por categoría, filtrable por periodo (fecha de creación) y categoría.</summary>
    public Task<Resultado<InformeResolucion>> GenerarReporteResolucionAsync(DateTime? desde, DateTime? hasta, int? categoriaId) =>
        EjecutarConValorAsync(async () =>
        {
            if (desde is not null && hasta is not null && desde.Value.Date > hasta.Value.Date)
                return Resultado<InformeResolucion>.Rechazado("La fecha inicial no puede ser posterior a la fecha final.");

            DateTime? desdeDia = desde?.Date;
            DateTime? hastaExclusivo = hasta?.Date.AddDays(1); // el día final se incluye completo

            var filas = await _repositorio.ObtenerResolucionPorCategoriaAsync(desdeDia, hastaExclusivo, categoriaId);
            var detalle = await _repositorio.ObtenerTicketsDelPeriodoAsync(desdeDia, hastaExclusivo, categoriaId);
            return Resultado<InformeResolucion>.Correcto(new InformeResolucion(filas, detalle));
        });

    // ================================================================== Manejo de errores

    // Regla rechazada por el modelo => Invalido (el usuario corrige). Cualquier otra excepción => Fallo.
    private async Task<Resultado> EjecutarAsync(Func<Task<Resultado>> accion)
    {
        try
        {
            return await accion();
        }
        catch (ReglaDeNegocioException ex)
        {
            return Resultado.Invalido(ex.Message);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Error de ejecución en TicketService");
            return Resultado.Fallo(MensajeFallo);
        }
    }

    private async Task<Resultado<T>> EjecutarConValorAsync<T>(Func<Task<Resultado<T>>> accion)
    {
        try
        {
            return await accion();
        }
        catch (ReglaDeNegocioException ex)
        {
            return Resultado<T>.Rechazado(ex.Message);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Error de ejecución en TicketService");
            return Resultado<T>.Error(MensajeFallo);
        }
    }
}
