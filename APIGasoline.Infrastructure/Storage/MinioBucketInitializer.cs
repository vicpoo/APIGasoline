using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Minio;
using Minio.DataModel.Args;

namespace APIGasoline.Infrastructure.Storage;

/// <summary>
/// Crea el bucket si no existe (el bucket es privado: solo se accede con URLs prefirmadas).
/// H-30d: si MinIO no responde al arrancar (por ejemplo, arranca después que la API), reintenta en segundo
/// plano con espera creciente en lugar de rendirse al primer intento. La API arranca igual.
/// </summary>
internal sealed class MinioBucketInitializer : BackgroundService
{
    private static readonly TimeSpan EsperaMaxima = TimeSpan.FromMinutes(5);

    private readonly MinioSettings _settings;
    private readonly ILogger<MinioBucketInitializer> _logger;

    public MinioBucketInitializer(MinioSettings settings, ILogger<MinioBucketInitializer> logger)
    {
        _settings = settings;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var espera = TimeSpan.FromSeconds(5);

        for (var intento = 1; !stoppingToken.IsCancellationRequested; intento++)
        {
            if (await IntentarAsync(intento, stoppingToken))
                return;

            try
            {
                await Task.Delay(espera, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            espera = TimeSpan.FromTicks(Math.Min(espera.Ticks * 2, EsperaMaxima.Ticks));
        }
    }

    private async Task<bool> IntentarAsync(int intento, CancellationToken stoppingToken)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));

            using var client = new MinioClient()
                .WithEndpoint(_settings.Endpoint)
                .WithCredentials(_settings.AccessKey, _settings.SecretKey)
                .WithRegion(_settings.Region)
                .WithSSL(_settings.UseSsl)
                .Build();

            var existe = await client.BucketExistsAsync(new BucketExistsArgs().WithBucket(_settings.Bucket), timeout.Token);

            if (!existe)
            {
                await client.MakeBucketAsync(new MakeBucketArgs().WithBucket(_settings.Bucket).WithLocation(_settings.Region), timeout.Token);
                _logger.LogInformation("Bucket de MinIO creado: {Bucket}", _settings.Bucket);
            }
            else
            {
                _logger.LogInformation("Bucket de MinIO listo: {Bucket}", _settings.Bucket);
            }

            return true;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "No se pudo verificar el bucket {Bucket} en {Endpoint} (intento {Intento}); se reintentará. ¿Está levantado MinIO?",
                _settings.Bucket, _settings.Endpoint, intento);
            return false;
        }
    }
}
