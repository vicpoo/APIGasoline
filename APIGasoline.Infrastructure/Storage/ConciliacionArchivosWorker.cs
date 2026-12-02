using APIGasoline.Application.Common.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace APIGasoline.Infrastructure.Storage;

/// <summary>
/// H-30a: compara periódicamente el bucket con la BD. Un archivo con más de
/// <see cref="MinioSettings.ConciliacionAntiguedadHoras"/> que ninguna fila usa es huérfano: quedó si la API
/// se cayó entre subirlo y confirmar la transacción, o si se perdió un borrado. Por defecto solo lo informa;
/// con <see cref="MinioSettings.ConciliacionBorrarHuerfanos"/> lo borra.
/// </summary>
internal sealed class ConciliacionArchivosWorker : BackgroundService
{
    private static readonly TimeSpan EsperaInicial = TimeSpan.FromMinutes(10);

    private readonly IServiceScopeFactory _scopes;
    private readonly MinioFileStorageService _storage;
    private readonly MinioSettings _settings;
    private readonly IDateTimeProvider _reloj;
    private readonly ILogger<ConciliacionArchivosWorker> _logger;

    public ConciliacionArchivosWorker(
        IServiceScopeFactory scopes,
        MinioFileStorageService storage,
        MinioSettings settings,
        IDateTimeProvider reloj,
        ILogger<ConciliacionArchivosWorker> logger)
    {
        _scopes = scopes;
        _storage = storage;
        _settings = settings;
        _reloj = reloj;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_settings.ConciliacionHabilitada)
            return;

        try
        {
            await Task.Delay(EsperaInicial, stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ConciliarAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Error al conciliar los archivos de MinIO contra la BD.");
                }

                await Task.Delay(TimeSpan.FromHours(_settings.ConciliacionIntervaloHoras), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    /// <returns>Cuántos huérfanos se encontraron.</returns>
    internal async Task<int> ConciliarAsync(CancellationToken cancellationToken)
    {
        IReadOnlySet<string> enUso;
        using (var scope = _scopes.CreateScope())
            enUso = await scope.ServiceProvider.GetRequiredService<IReferenciasArchivo>().GetLlavesEnUsoAsync(cancellationToken);

        // MinIO reporta UTC; la BD y el reloj de la API usan hora local
        var limite = _reloj.Now.ToUniversalTime().AddHours(-_settings.ConciliacionAntiguedadHoras);
        var huerfanos = new List<string>();

        await foreach (var (llave, modificado) in _storage.ListarAsync(cancellationToken))
        {
            if (modificado is { } fecha && fecha.ToUniversalTime() <= limite && !enUso.Contains(llave))
                huerfanos.Add(llave);
        }

        if (huerfanos.Count == 0)
            return 0;

        if (!_settings.ConciliacionBorrarHuerfanos)
        {
            _logger.LogWarning(
                "Conciliación de archivos: {Cantidad} archivos en MinIO que ninguna fila usa (no se borraron; Minio:ConciliacionBorrarHuerfanos = false). Ejemplos: {Ejemplos}",
                huerfanos.Count, string.Join(", ", huerfanos.Take(5)));
            return huerfanos.Count;
        }

        var borrados = 0;
        using (var scope = _scopes.CreateScope())
        {
            var referencias = scope.ServiceProvider.GetRequiredService<IReferenciasArchivo>();

            foreach (var llave in huerfanos)
            {
                // Se vuelve a revisar justo antes de borrar: entre la lectura y ahora pudo quedar en uso
                if (!await referencias.EstaReferenciadaAsync(llave, cancellationToken) && await _storage.IntentarEliminarAsync(llave))
                    borrados++;
            }
        }

        _logger.LogInformation("Conciliación de archivos: {Borrados} de {Cantidad} archivos huérfanos borrados.", borrados, huerfanos.Count);
        return huerfanos.Count;
    }
}
