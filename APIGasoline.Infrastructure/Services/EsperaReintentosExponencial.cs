using APIGasoline.Application.Common.Interfaces;

namespace APIGasoline.Infrastructure.Services;

/// <summary>Espera exponencial con azar: 50, 100, 200 ms... más 0 a 25 ms.</summary>
internal sealed class EsperaReintentosExponencial : IEsperaReintentos
{
    public Task EsperarAsync(int intento, CancellationToken cancellationToken)
        => Task.Delay(Espera(intento, Random.Shared.Next(0, 25)), cancellationToken);

    internal static TimeSpan Espera(int intento, int azarMs)
        => TimeSpan.FromMilliseconds(25 * Math.Pow(2, Math.Max(intento, 1) - 1) + azarMs);
}
