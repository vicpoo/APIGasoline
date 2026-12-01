using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Exceptions;

namespace APIGasoline.Domain.Entities;

/// Flujo: Pendiente → Aprobada | Rechazada | Cancelada.  Aprobada → Cancelada | Finalizada.
public class SolicitudReserva
{
    public const int MotivoMaxLength = 255;
    public const int ObservacionesMaxLength = 500;

    public Guid SolicitudReservaId { get; private set; } = Guid.CreateVersion7();
    public Guid EmpresaId { get; private set; }
    public Guid CarroId { get; private set; }
    public Guid EmpleadoSolicitanteId { get; private set; }

    /// <summary>
    /// v8. Para qué necesita el carro el solicitante (lo escribe al enviar la solicitud).
    /// Obligatorio en solicitudes nuevas; las anteriores a v8 lo tienen en NULL.
    /// </summary>
    public string? MotivoSolicitud { get; private set; }

    /// La asigna la base de datos al insertar (default now()).
    public DateTime? FechaSolicitud { get; private set; }

    public EstadoSolicitudReserva Estado { get; private set; } = EstadoSolicitudReserva.Pendiente;
    public Guid? EmpleadoConfirmadorId { get; private set; }
    public DateTime? FechaResolucion { get; private set; }
    public string? MotivoResolucion { get; private set; }

    /// <summary>Cuándo el operador liberó el carro (HU-USO-04 / HU-EST-02).</summary>
    public DateTime? FechaLiberacion { get; private set; }

    /// <summary>Observaciones opcionales al devolver el carro (HU-USO-04).</summary>
    public string? ObservacionesLiberacion { get; private set; }

    // Requerido por Entity Framework
    private SolicitudReserva()
    {
    }

    /// <param name="solicitudReservaId">
    /// H-06: UUID generado en el teléfono (offline-first, opcional). Si la respuesta se pierde y la app reenvía,
    /// la API reconoce la misma solicitud en lugar de responder "ya tiene una solicitud pendiente".
    /// </param>
    public static SolicitudReserva Crear(Guid empresaId, Guid carroId, Guid empleadoSolicitanteId, string motivo, Guid? solicitudReservaId = null)
    {
        if (solicitudReservaId == Guid.Empty)
            throw new DomainException("El id de la solicitud no es válido.");

        if (empresaId == Guid.Empty)
            throw new DomainException("El id de la empresa es obligatorio.");

        if (carroId == Guid.Empty)
            throw new DomainException("El id del carro es obligatorio.");

        if (empleadoSolicitanteId == Guid.Empty)
            throw new DomainException("El id del empleado solicitante es obligatorio.");

        var motivoNormalizado = NormalizarMotivo(motivo)
            ?? throw new DomainException("El motivo de la solicitud es obligatorio.");

        var solicitud = new SolicitudReserva
        {
            EmpresaId = empresaId,
            CarroId = carroId,
            EmpleadoSolicitanteId = empleadoSolicitanteId,
            MotivoSolicitud = motivoNormalizado,
            Estado = EstadoSolicitudReserva.Pendiente
        };

        if (solicitudReservaId is { } id)
            solicitud.SolicitudReservaId = id;

        return solicitud;
    }

    /// <summary>
    /// H-07: true si la reserva permitía usar el carro en <paramref name="fechaInicio"/> (el inicio de un viaje).
    /// - Aprobada: sí.
    /// - Liberada (finalizada) o cancelada después de haber sido aprobada: solo si el viaje empezó ANTES de
    ///   la liberación o cancelación. Es el viaje que el operador hizo sin red mientras un administrador le
    ///   quitaba el carro; sus datos son reales y no se deben perder.
    /// - Pendiente o rechazada: no.
    /// </summary>
    public bool PermitiaIniciarViajeEn(DateTime fechaInicio) => Estado switch
    {
        EstadoSolicitudReserva.Aprobada => true,
        EstadoSolicitudReserva.Finalizada => FechaLiberacion is { } liberada && fechaInicio < liberada,
        EstadoSolicitudReserva.Cancelada => EmpleadoConfirmadorId is not null
                                            && FechaResolucion is { } cancelada
                                            && fechaInicio < cancelada,
        _ => false
    };

    public bool EstaPendiente => Estado == EstadoSolicitudReserva.Pendiente;
    public bool EstaAprobada => Estado == EstadoSolicitudReserva.Aprobada;

    public void Aprobar(Guid empleadoConfirmadorId, DateTime fecha, string? motivo = null)
    {
        ValidarResolucion(empleadoConfirmadorId, "aprobar");

        Estado = EstadoSolicitudReserva.Aprobada;
        EmpleadoConfirmadorId = empleadoConfirmadorId;
        FechaResolucion = fecha;
        MotivoResolucion = NormalizarMotivo(motivo);
    }

    public void Rechazar(Guid empleadoConfirmadorId, DateTime fecha, string motivo)
    {
        ValidarResolucion(empleadoConfirmadorId, "rechazar");

        var motivoNormalizado = NormalizarMotivo(motivo)
            ?? throw new DomainException("El motivo es obligatorio para rechazar una solicitud.");

        Estado = EstadoSolicitudReserva.Rechazada;
        EmpleadoConfirmadorId = empleadoConfirmadorId;
        FechaResolucion = fecha;
        MotivoResolucion = motivoNormalizado;
    }

    /// Se puede cancelar una solicitud pendiente o una ya aprobada.
    /// Si estaba aprobada, quien la cancela debe liberar el carro.
    public void Cancelar(DateTime fecha, string? motivo = null)
    {
        if (Estado is not (EstadoSolicitudReserva.Pendiente or EstadoSolicitudReserva.Aprobada))
            throw new DomainException($"No se puede cancelar una solicitud en estado {Estado}.");

        Estado = EstadoSolicitudReserva.Cancelada;
        FechaResolucion = fecha;
        MotivoResolucion = NormalizarMotivo(motivo);
    }

    /// <summary>
    /// El operador terminó de usar el carro y lo libera (HU-USO-04). Solo aplica a una reserva aprobada.
    /// Quien llama debe liberar el carro.
    /// </summary>
    public void Finalizar(DateTime fechaLiberacion, string? observaciones = null)
    {
        if (!EstaAprobada)
        {
            throw new ConflictoDominioException(
                $"Solo se puede liberar una reserva aprobada (estado actual: {Estado}).",
                CodigosDominio.ReservaNoAprobada,
                new Dictionary<string, object?> { ["estado"] = Estado });
        }

        if (fechaLiberacion == default)
            throw new DomainException("La fecha de liberación es obligatoria.");

        var observacionesNormalizadas = string.IsNullOrWhiteSpace(observaciones) ? null : observaciones.Trim();

        if (observacionesNormalizadas is not null && observacionesNormalizadas.Length > ObservacionesMaxLength)
            throw new DomainException($"Las observaciones no pueden exceder {ObservacionesMaxLength} caracteres.");

        Estado = EstadoSolicitudReserva.Finalizada;
        FechaLiberacion = fechaLiberacion;
        ObservacionesLiberacion = observacionesNormalizadas;
    }

    /// <summary>
    /// H-05: true si la reserva ya se liberó en <paramref name="fechaLiberacion"/> (reintento del mismo "Dejar carro").
    /// Sin fecha (la API usa la hora en que llega) basta con que ya esté liberada.
    /// </summary>
    public bool YaLiberadaCon(DateTime? fechaLiberacion)
        => Estado == EstadoSolicitudReserva.Finalizada
           && (fechaLiberacion is null
               || (FechaLiberacion is { } liberada && Math.Abs((liberada - fechaLiberacion.Value).Ticks) < TimeSpan.TicksPerSecond));

    private void ValidarResolucion(Guid empleadoConfirmadorId, string accion)
    {
        if (!EstaPendiente)
            throw new DomainException($"Solo se puede {accion} una solicitud pendiente (estado actual: {Estado}).");

        if (empleadoConfirmadorId == Guid.Empty)
            throw new DomainException("El id del empleado confirmador es obligatorio.");

        if (empleadoConfirmadorId == EmpleadoSolicitanteId)
            throw new DomainException($"Un empleado no puede {accion} su propia solicitud.");
    }

    private static string? NormalizarMotivo(string? motivo)
    {
        var normalizado = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();

        if (normalizado is not null && normalizado.Length > MotivoMaxLength)
            throw new DomainException($"El motivo no puede exceder {MotivoMaxLength} caracteres.");

        return normalizado;
    }
}
