namespace APIGasoline.Domain.Exceptions;

/// <summary>
/// Códigos de los conflictos de estado que lanza el dominio (<see cref="ConflictoDominioException"/>, 409).
/// La app decide con ellos si su cambio ya estaba aplicado o si debe descartarlo.
/// </summary>
public static class CodigosDominio
{
    /// <summary>Finalizar o interrumpir un viaje que ya está cerrado de OTRA forma (otra fecha, otro kilometraje o el otro estado). Datos: estado.</summary>
    public const string ViajeYaCerrado = "VIAJE_YA_CERRADO";

    /// <summary>Pausar o reanudar un viaje que ya no está en curso. Datos: estado.</summary>
    public const string ViajeNoEnCurso = "VIAJE_NO_EN_CURSO";

    /// <summary>Pausar un viaje que ya tiene OTRA pausa abierta (con otra fecha de inicio).</summary>
    public const string YaEnPausa = "YA_EN_PAUSA";

    /// <summary>Reanudar un viaje que no está en pausa (y no es el reintento de la última reanudación).</summary>
    public const string NoEnPausa = "NO_EN_PAUSA";

    /// <summary>Liberar una reserva que no está aprobada (ya se liberó en otro momento, se canceló, etc.). Datos: estado.</summary>
    public const string ReservaNoAprobada = "RESERVA_NO_APROBADA";
}
