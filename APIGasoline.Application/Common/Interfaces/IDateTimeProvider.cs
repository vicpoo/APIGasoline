namespace APIGasoline.Application.Common.Interfaces;

/// <summary>
/// Abstrae la hora actual para no depender del reloj del sistema en la lógica (y poder probarla).
/// H-09: la API guarda y compara todo en UTC. Para mostrar una fecha o calcular un día de calendario
/// se convierte en el borde con <see cref="Fechas.ZonaNegocio"/>.
/// </summary>
public interface IDateTimeProvider
{
    /// <summary>Hora actual en UTC (Kind = Utc).</summary>
    DateTime UtcNow { get; }
}
