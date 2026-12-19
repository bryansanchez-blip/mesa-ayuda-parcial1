namespace MesaDeAyuda.Models;

public record Categoria(int Id, string Nombre);

/// <summary>Estado del flujo. EsInicial: estado de los tickets nuevos. EsFinal: ticket cerrado.
/// EsReapertura: estado al que pasa un ticket cerrado cuando se reabre.</summary>
public record Estado(int Id, string Nombre, bool EsInicial, bool EsFinal, bool EsReapertura);

public record Tecnico(int Id, string Nombre, string Especialidad, bool Activo);

/// <summary>Un cambio de estado del historial (nunca se edita ni se elimina).</summary>
public record CambioEstado(int Id, string EstadoAnterior, string EstadoNuevo, DateTime Fecha, string Motivo);

public record Comentario(int Id, string Texto, DateTime Fecha);

public record ConteoEstado(string Estado, bool EsFinal, int Cantidad);

/// <summary>Cantidades del conjunto completo de tickets, sin importar los filtros del listado.</summary>
public record ConteoTickets(int Total, int Pendientes, int Concluidos, IReadOnlyList<ConteoEstado> PorEstado);

// ---------------------------------------------------------------- Reportes

/// <summary>Una fila del reporte de carga de trabajo. TecnicoId y Activo son null en la fila "Sin asignar".</summary>
public record FilaCarga(int? TecnicoId, string Nombre, string Especialidad, bool? Activo,
    int Pendientes, int Altas, int Medias, int Bajas);

/// <summary>Reporte 1: pendientes por técnico (resumen) y los tickets pendientes que lo componen (detalle).</summary>
public record InformeCarga(IReadOnlyList<FilaCarga> Filas, IReadOnlyList<Ticket> Detalle)
{
    public int TotalPendientes => Filas.Sum(f => f.Pendientes);
    public int TotalAltas => Filas.Sum(f => f.Altas);
    public int TotalMedias => Filas.Sum(f => f.Medias);
    public int TotalBajas => Filas.Sum(f => f.Bajas);
}

/// <summary>Una fila del reporte de resolución por categoría. DiasPromedio es null si no hay tickets con cierre vigente.</summary>
public record FilaCategoria(int CategoriaId, string Categoria, int Creados, int Pendientes, int Cerrados,
    int Reaperturas, double? DiasPromedio);

/// <summary>Un ticket del detalle del reporte 2, con su cantidad de reaperturas.</summary>
public record FilaTicketReporte(int Id, string Titulo, string Categoria, string Prioridad, string Estado,
    DateTime Creado, DateTime? Cierre, int Reaperturas);

/// <summary>Reporte 2: tickets, cierres y reaperturas por categoría en un periodo.</summary>
public record InformeResolucion(IReadOnlyList<FilaCategoria> Filas, IReadOnlyList<FilaTicketReporte> Detalle)
{
    public int TotalCreados => Filas.Sum(f => f.Creados);
    public int TotalPendientes => Filas.Sum(f => f.Pendientes);
    public int TotalCerrados => Filas.Sum(f => f.Cerrados);
    public int TotalReaperturas => Filas.Sum(f => f.Reaperturas);

    /// <summary>Promedio general en días, de los tickets con cierre vigente del detalle.</summary>
    public double? DiasPromedioGeneral
    {
        get
        {
            var cerrados = Detalle.Where(t => t.Cierre is not null).ToList();
            return cerrados.Count == 0 ? null : cerrados.Average(t => (t.Cierre!.Value - t.Creado).TotalDays);
        }
    }
}
