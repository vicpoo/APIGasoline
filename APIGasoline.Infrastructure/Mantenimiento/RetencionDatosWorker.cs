using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Domain.Enums;
using APIGasoline.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace APIGasoline.Infrastructure.Mantenimiento;

/// <summary>
/// H-32: purga periódica y por lotes del outbox ya procesado y de las notificaciones leídas viejas.
/// Antes no había retención: las dos tablas crecían sin fin.
/// </summary>
internal sealed class RetencionDatosWorker : BackgroundService
{
    private static readonly TimeSpan EsperaInicial = TimeSpan.FromMinutes(5);

    private readonly IServiceScopeFactory _scopes;
    private readonly RetencionSettings _settings;
    private readonly ILogger<RetencionDatosWorker> _logger;

    public RetencionDatosWorker(IServiceScopeFactory scopes, RetencionSettings settings, ILogger<RetencionDatosWorker> logger)
    {
        _scopes = scopes;
        _settings = settings;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_settings.Habilitada)
            return;

        try
        {
            await Task.Delay(EsperaInicial, stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await PurgarAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Error en la purga de datos viejos (outbox y notificaciones).");
                }

                await Task.Delay(TimeSpan.FromHours(_settings.IntervaloHoras), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    internal async Task<(int Outbox, int Notificaciones)> PurgarAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopes.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ahora = scope.ServiceProvider.GetRequiredService<IDateTimeProvider>().UtcNow;

        var limiteOutbox = ahora.AddDays(-_settings.OutboxDias);
        var outbox = await BorradoPorLotes.EjecutarAsync((lote, ct) => context.OutboxMensajes
            .Where(m => (m.Estado == EstadoOutbox.Enviado || m.Estado == EstadoOutbox.Fallido)
                        && m.FechaProcesado != null && m.FechaProcesado < limiteOutbox)
            .OrderBy(m => m.OutboxMensajeId)
            .Take(lote)
            .ExecuteDeleteAsync(ct), _settings.TamanoLote, cancellationToken);

        var limiteNotificaciones = ahora.AddDays(-_settings.NotificacionesLeidasDias);
        var notificaciones = await BorradoPorLotes.EjecutarAsync((lote, ct) => context.Notificaciones
            .Where(n => n.Leida && n.FechaEnvio != null && n.FechaEnvio < limiteNotificaciones)
            .OrderBy(n => n.NotificacionId)
            .Take(lote)
            .ExecuteDeleteAsync(ct), _settings.TamanoLote, cancellationToken);

        if (outbox + notificaciones > 0)
            _logger.LogInformation("Retención: {Outbox} mensajes del outbox y {Notificaciones} notificaciones leídas borrados.", outbox, notificaciones);

        return (outbox, notificaciones);
    }
}
