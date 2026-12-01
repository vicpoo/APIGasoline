namespace APIGasoline.Application.Common.Interfaces;

/// <summary>
/// Espera entre reintentos de una operación que chocó con otra simultánea (H-28). Inyectable para que las
/// pruebas no esperen de verdad ni dependan del azar. La implementación real (Infrastructure) espera
/// 50, 100, 200 ms... con algo de azar para que dos peticiones no reintenten al mismo tiempo.
/// </summary>
public interface IEsperaReintentos
{
    /// <param name="intento">El intento que viene (2 = primer reintento).</param>
    Task EsperarAsync(int intento, CancellationToken cancellationToken);
}
