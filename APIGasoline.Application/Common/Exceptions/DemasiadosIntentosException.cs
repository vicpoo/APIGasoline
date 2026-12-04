namespace APIGasoline.Application.Common.Exceptions;

/// <summary>
/// H-15: la cuenta está en pausa por intentos fallidos de inicio de sesión. Responde 429 con
/// Retry-After y codigo DEMASIADAS_SOLICITUDES.
/// </summary>
public sealed class DemasiadosIntentosException : Exception
{
    public DemasiadosIntentosException(TimeSpan reintentarEn)
        : base($"Demasiados intentos fallidos. Espera {Math.Max(1, (int)Math.Ceiling(reintentarEn.TotalSeconds))} segundos e inténtalo de nuevo.")
    {
        ReintentarEn = reintentarEn;
    }

    public TimeSpan ReintentarEn { get; }
}
