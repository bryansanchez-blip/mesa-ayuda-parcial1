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
