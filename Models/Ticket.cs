namespace MesaDeAyuda.Models;

/// <summary>Se lanza cuando un cambio viola una regla del modelo (dato inválido o estado no permitido).</summary>
public class ReglaDeNegocioException : Exception
{
    public ReglaDeNegocioException(string mensaje) : base(mensaje) { }
}

/// <summary>Clase de cambio de estado que resulta de aplicar las reglas a un ticket.</summary>
public enum TipoCambio
{
    Normal,      // entre estados pendientes de resolución
    Cierre,      // hacia un estado final
    Reapertura   // desde un estado final hacia el estado de reapertura
}

/// <summary>
/// Modelo del ticket. Los setters son privados: los datos solo cambian mediante el constructor,
/// Editar y Reconstruir, que validan antes de asignar. Las reglas de estado y de asignación
/// se consultan con ValidarCambioEstado y ValidarAsignacion antes de escribir en la base.
/// </summary>
public class Ticket
{
    public const int LongitudMaximaTitulo = 100;
    public const int LongitudMaximaDescripcion = 500;
    public const int LongitudMaximaMotivo = 500;
    public static readonly IReadOnlyList<string> PrioridadesPermitidas = new[] { "Baja", "Media", "Alta" };

    public int Id { get; private set; }
    public string Titulo { get; private set; } = "";
    public string Descripcion { get; private set; } = "";
    public int CategoriaId { get; private set; }
    public string? CategoriaNombre { get; private set; }
    public string Prioridad { get; private set; } = "";
    public int EstadoId { get; private set; }
    public string EstadoNombre { get; private set; } = "";
    public bool EstadoEsFinal { get; private set; }
    public int? TecnicoId { get; private set; }
    public string? TecnicoNombre { get; private set; }
    public bool TecnicoActivo { get; private set; }
    public DateTime FechaCreacion { get; private set; }
    public DateTime? FechaCierre { get; private set; }

    /// <summary>Un ticket está cerrado cuando su estado es final; los demás están pendientes de resolución.</summary>
    public bool EstaCerrado => EstadoEsFinal;
    public bool TieneResponsable => TecnicoId is not null;
    public bool ResponsableActivo => TecnicoId is not null && TecnicoActivo;

    /// <summary>Texto para mostrar: nombre del responsable o "Sin asignar".</summary>
    public string Responsable =>
        TecnicoNombre is null ? "Sin asignar"
        : TecnicoActivo ? TecnicoNombre
        : $"{TecnicoNombre} (inactivo)";

    /// <summary>Crea un ticket nuevo: siempre nace en el estado inicial, sin responsable y con datos válidos.</summary>
    public Ticket(string? titulo, string? descripcion, int categoriaId, string? prioridad,
                  Estado estadoInicial, DateTime fechaCreacion)
    {
        AplicarDatos(titulo, descripcion, categoriaId, prioridad);
        EstadoId = estadoInicial.Id;
        EstadoNombre = estadoInicial.Nombre;
        EstadoEsFinal = estadoInicial.EsFinal;
        FechaCreacion = fechaCreacion;
    }

    private Ticket() { }

    /// <summary>Reconstruye un ticket leído de la base de datos (ya fue validado al guardarse).</summary>
    public static Ticket Reconstruir(int id, string titulo, string descripcion, int categoriaId,
        string? categoriaNombre, string prioridad, int estadoId, string estadoNombre, bool estadoEsFinal,
        int? tecnicoId, string? tecnicoNombre, bool tecnicoActivo,
        DateTime fechaCreacion, DateTime? fechaCierre)
    {
        return new Ticket
        {
            Id = id,
            Titulo = titulo,
            Descripcion = descripcion,
            CategoriaId = categoriaId,
            CategoriaNombre = categoriaNombre,
            Prioridad = prioridad,
            EstadoId = estadoId,
            EstadoNombre = estadoNombre,
            EstadoEsFinal = estadoEsFinal,
            TecnicoId = tecnicoId,
            TecnicoNombre = tecnicoNombre,
            TecnicoActivo = tecnicoActivo,
            FechaCreacion = fechaCreacion,
            FechaCierre = fechaCierre
        };
    }

    /// <summary>Modifica título, descripción, categoría y prioridad. Un ticket cerrado debe reabrirse primero.</summary>
    public void Editar(string? titulo, string? descripcion, int categoriaId, string? prioridad)
    {
        if (EstaCerrado)
            throw new ReglaDeNegocioException("Un ticket cerrado debe reabrirse antes de modificar sus datos.");
        AplicarDatos(titulo, descripcion, categoriaId, prioridad);
    }

    /// <summary>
    /// Comprueba que asignar (o retirar, con tecnico = null) el responsable está permitido.
    /// Un técnico inactivo no puede recibir nuevas asignaciones y un ticket cerrado debe reabrirse primero.
    /// </summary>
    public void ValidarAsignacion(Tecnico? tecnico)
    {
        if (EstaCerrado)
            throw new ReglaDeNegocioException("Un ticket cerrado debe reabrirse antes de cambiar su responsable.");
        if (tecnico is not null && !tecnico.Activo)
            throw new ReglaDeNegocioException($"{tecnico.Nombre} está inactivo y no puede recibir nuevas asignaciones.");
    }

    /// <summary>
    /// Comprueba que pasar al estado indicado está permitido y devuelve de qué clase de cambio se trata.
    /// Lanza ReglaDeNegocioException con una explicación comprensible si no lo está.
    /// </summary>
    public TipoCambio ValidarCambioEstado(Estado nuevo, string? motivo, DateTime ahora)
    {
        if (nuevo.Id == EstadoId)
            throw new ReglaDeNegocioException(
                $"El ticket ya está en el estado '{EstadoNombre}'; no se registró ningún cambio.");
        if (string.IsNullOrWhiteSpace(motivo))
            throw new ReglaDeNegocioException("Indique el motivo del cambio de estado.");
        if (motivo.Trim().Length > LongitudMaximaMotivo)
            throw new ReglaDeNegocioException($"El motivo no puede superar {LongitudMaximaMotivo} caracteres.");
        if (ahora < FechaCreacion)
            throw new ReglaDeNegocioException("La fecha del cambio no puede ser anterior a la creación del ticket.");

        if (EstaCerrado)
        {
            if (!nuevo.EsReapertura)
                throw new ReglaDeNegocioException("Un ticket cerrado solo puede reabrirse; use la acción Reabrir.");
            return TipoCambio.Reapertura;
        }

        if (nuevo.EsFinal)
        {
            if (!TieneResponsable)
                throw new ReglaDeNegocioException(
                    "Para cerrar el ticket debe tener un responsable. Asigne un técnico activo antes de cerrar.");
            if (!TecnicoActivo)
                throw new ReglaDeNegocioException(
                    $"El responsable actual ({TecnicoNombre}) está inactivo. Asigne un técnico activo antes de cerrar.");
            return TipoCambio.Cierre;
        }

        return TipoCambio.Normal;
    }

    // Valida TODO antes de asignar nada, para que un cambio inválido no deje el objeto a medias.
    private void AplicarDatos(string? titulo, string? descripcion, int categoriaId, string? prioridad)
    {
        if (string.IsNullOrWhiteSpace(titulo))
            throw new ReglaDeNegocioException("El título no puede estar vacío.");
        if (titulo.Trim().Length > LongitudMaximaTitulo)
            throw new ReglaDeNegocioException($"El título no puede superar {LongitudMaximaTitulo} caracteres.");
        if (string.IsNullOrWhiteSpace(descripcion))
            throw new ReglaDeNegocioException("La descripción no puede estar vacía.");
        if (descripcion.Trim().Length > LongitudMaximaDescripcion)
            throw new ReglaDeNegocioException($"La descripción no puede superar {LongitudMaximaDescripcion} caracteres.");
        if (categoriaId <= 0)
            throw new ReglaDeNegocioException("Seleccione una categoría.");

        string? prioridadValida = PrioridadesPermitidas
            .FirstOrDefault(p => p.Equals(prioridad?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (prioridadValida is null)
            throw new ReglaDeNegocioException("Prioridad no permitida. Debe ser: Baja, Media o Alta.");

        Titulo = titulo.Trim();
        Descripcion = descripcion.Trim();
        CategoriaId = categoriaId;
        CategoriaNombre = null; // el nombre se obtiene de la base al recargar
        Prioridad = prioridadValida;
    }
}
