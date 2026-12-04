using APIGasoline.Domain.Exceptions;

namespace APIGasoline.Application.Common.Exceptions;

/// <summary>
/// 409. <see cref="Codigo"/> y <see cref="Datos"/> viajan en el ProblemDetails (extensiones "codigo" y los
/// nombres de <see cref="Datos"/>) para que la app pueda decidir qué hacer sin leer el texto del mensaje.
/// </summary>
public class ConflictException : Exception
{
    public ConflictException(string message) : base(message)
    {
    }

    public ConflictException(string message, string codigo, IReadOnlyDictionary<string, object?>? datos = null) : base(message)
    {
        Codigo = codigo;
        Datos = datos;
    }

    /// <summary>Código estable para la app (ver <see cref="CodigosConflicto"/>).</summary>
    public string? Codigo { get; }

    public IReadOnlyDictionary<string, object?>? Datos { get; }
}

/// <summary>Códigos de conflicto que la app móvil interpreta.</summary>
public static class CodigosConflicto
{
    /// <summary>El carro ya tiene OTRO viaje en curso. Datos: viajeId, empleadoOperadorId, fechaInicio.</summary>
    public const string ViajeEnCurso = "VIAJE_EN_CURSO";

    /// <summary>El UUID mandado por la app ya existe con otros datos (no es un reintento).</summary>
    public const string IdDuplicado = "ID_DUPLICADO";

    /// <summary>Ya hay una carga del mismo viaje en la misma fecha y hora.</summary>
    public const string CargaMismaFecha = "CARGA_MISMA_FECHA";

    /// <summary>
    /// Otro celular guardó un cambio MÁS RECIENTE de ese carro (por la hora en que se hizo): este ya no se
    /// aplica. La app descarta su cambio y se queda con el del servidor.
    /// </summary>
    public const string CambioMasReciente = "CAMBIO_MAS_RECIENTE";

    /// <summary>H-06: el empleado ya tiene una solicitud pendiente para ese carro. Datos: solicitudReservaId.</summary>
    public const string SolicitudPendiente = "SOLICITUD_PENDIENTE";

    /// <summary>H-06: ya hay otro carro con esas placas en la empresa. Datos: carroId.</summary>
    public const string PlacasDuplicadas = "PLACAS_DUPLICADAS";

    /// <summary>
    /// H-07: la reserva no permitía usar el carro cuando empezó el viaje (no estaba aprobada, o se liberó o
    /// canceló antes del inicio). Datos: solicitudReservaId, estado.
    /// </summary>
    public const string ReservaNoVigente = "RESERVA_NO_VIGENTE";

    /// <summary>Iniciar un viaje sin reserva con el carro ocupado, en mantenimiento o dado de baja. Datos: estado.</summary>
    public const string CarroNoDisponible = "CARRO_NO_DISPONIBLE";

    // Conflictos de estado que lanza el dominio (ConflictoDominioException); se repiten aquí para tener
    // el catálogo completo en un solo lugar.

    /// <summary>Finalizar o interrumpir un viaje ya cerrado de otra forma. Datos: estado.</summary>
    public const string ViajeYaCerrado = CodigosDominio.ViajeYaCerrado;

    /// <summary>Pausar o reanudar un viaje que ya no está en curso. Datos: estado.</summary>
    public const string ViajeNoEnCurso = CodigosDominio.ViajeNoEnCurso;

    /// <summary>Pausar con OTRA pausa abierta.</summary>
    public const string YaEnPausa = CodigosDominio.YaEnPausa;

    /// <summary>Reanudar un viaje que no está en pausa.</summary>
    public const string NoEnPausa = CodigosDominio.NoEnPausa;

    /// <summary>Liberar una reserva que no está aprobada. Datos: estado.</summary>
    public const string ReservaNoAprobada = CodigosDominio.ReservaNoAprobada;
}
