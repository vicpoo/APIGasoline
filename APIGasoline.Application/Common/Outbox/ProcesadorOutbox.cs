using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Features.RutasProcesadas.Commands;
using APIGasoline.Application.Features.RutasProcesadas.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Exceptions;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Domain.Outbox;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace APIGasoline.Application.Common.Outbox;

/// <summary>
/// Una vuelta del worker: aparta un lote de mensajes pendientes, los procesa y guarda el resultado de cada uno.
/// Tipos: notificaciones push, (H-04) el recálculo de la ruta de un viaje cerrado y (H-30) el borrado de
/// archivos que la BD dejó de usar.
/// </summary>
public sealed class ProcesadorOutbox
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPushNotificationService _push;
    private readonly IDateTimeProvider _dateTime;
    private readonly OutboxSettings _settings;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<ProcesadorOutbox> _logger;

    public ProcesadorOutbox(
        IUnitOfWork unitOfWork,
        IPushNotificationService push,
        IDateTimeProvider dateTime,
        OutboxSettings settings,
        IServiceScopeFactory scopes,
        ILogger<ProcesadorOutbox> logger)
    {
        _unitOfWork = unitOfWork;
        _push = push;
        _dateTime = dateTime;
        _settings = settings;
        _scopes = scopes;
        _logger = logger;
    }

    /// <returns>Cuántos mensajes se procesaron.</returns>
    public async Task<int> ProcesarLoteAsync(CancellationToken cancellationToken = default)
    {
        var mensajes = await TomarAsync(cancellationToken);

        foreach (var mensaje in mensajes)
        {
            await ProcesarAsync(mensaje, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return mensajes.Count;
    }

    // Transacción corta: solo para apartar los mensajes. El envío ocurre fuera de ella.
    private async Task<IReadOnlyList<OutboxMensaje>> TomarAsync(CancellationToken cancellationToken)
    {
        var ahora = _dateTime.UtcNow;
        var bloqueo = TimeSpan.FromSeconds(_settings.BloqueoSegundos);

        IReadOnlyList<OutboxMensaje> mensajes = [];

        await _unitOfWork.EjecutarEnTransaccionAsync(async ct =>
        {
            mensajes = await _unitOfWork.OutboxMensajes.TomarPendientesAsync(_settings.TamanoLote, ahora, ct);

            foreach (var mensaje in mensajes)
                mensaje.MarcarProcesando(ahora, bloqueo);
        }, cancellationToken);

        return mensajes;
    }

    private async Task ProcesarAsync(OutboxMensaje mensaje, CancellationToken cancellationToken)
    {
        try
        {
            switch (mensaje.Tipo)
            {
                case TiposOutbox.NotificacionPush:
                    await EnviarPushAsync(mensaje, cancellationToken);
                    break;

                case TiposOutbox.ProcesarRuta:
                    await ProcesarRutaAsync(mensaje, cancellationToken);
                    break;

                case TiposOutbox.EliminarArchivo:
                    await EliminarArchivoAsync(mensaje, cancellationToken);
                    break;

                default:
                    mensaje.RegistrarFallo($"Tipo de mensaje desconocido: {mensaje.Tipo}.", _dateTime.UtcNow);
                    break;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Queda "procesando"; al vencer el bloqueo se vuelve a tomar
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo procesar el mensaje del outbox {OutboxMensajeId} ({Tipo}).", mensaje.OutboxMensajeId, mensaje.Tipo);
            mensaje.RegistrarFallo(ex.Message, _dateTime.UtcNow);
        }
    }

    /// <summary>
    /// H-04: recalcula la ruta en un scope propio (otro DbContext): si el cálculo falla a la mitad, sus cambios
    /// no se mezclan con el estado del mensaje. Un viaje que ya no existe o que se reabrió no se reintenta.
    /// </summary>
    /// <summary>
    /// H-30a: borra el archivo si ninguna fila lo usa. Si MinIO falla, la excepción deja el mensaje con
    /// fallo y el worker lo reintenta más tarde.
    /// </summary>
    private async Task EliminarArchivoAsync(OutboxMensaje mensaje, CancellationToken cancellationToken)
    {
        var llave = EliminacionArchivos.LeerLlave(mensaje.Payload);

        using var scope = _scopes.CreateScope();

        if (await scope.ServiceProvider.GetRequiredService<IReferenciasArchivo>().EstaReferenciadaAsync(llave, cancellationToken))
        {
            mensaje.MarcarEnviado(_dateTime.UtcNow, "Sin borrar: el archivo sigue en uso.");
            return;
        }

        await scope.ServiceProvider.GetRequiredService<IFileStorageService>().EliminarAsync(llave, cancellationToken);
        mensaje.MarcarEnviado(_dateTime.UtcNow);
    }

    private async Task ProcesarRutaAsync(OutboxMensaje mensaje, CancellationToken cancellationToken)
    {
        var viajeId = ProgramacionRuta.LeerViajeId(mensaje.Payload);

        try
        {
            using var scope = _scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ProcesarRutaViajeCommand(viajeId), cancellationToken);
            mensaje.MarcarEnviado(_dateTime.UtcNow);
        }
        catch (Exception ex) when (ex is NotFoundException or DomainException or BadRequestException)
        {
            mensaje.MarcarEnviado(_dateTime.UtcNow, $"Sin recalcular: {ex.Message}");
        }
    }

    private async Task EnviarPushAsync(OutboxMensaje mensaje, CancellationToken cancellationToken)
    {
        var payload = MensajesPush.Leer(mensaje.Payload);
        var dispositivos = await _unitOfWork.Dispositivos.GetActivosByEmpleadoAsync(payload.EmpleadoDestinatarioId, cancellationToken);

        if (dispositivos.Count == 0)
        {
            // La notificación sigue en la bandeja de la app; solo no hay a qué celular mandarla
            mensaje.MarcarEnviado(_dateTime.UtcNow, "Sin dispositivos activos.");
            return;
        }

        var resultado = await _push.EnviarAsync(
            new MensajePush(
                dispositivos.Select(d => d.TokenFcm).ToList(),
                payload.Titulo,
                payload.Cuerpo,
                MensajesPush.Datos(payload)),
            cancellationToken);

        var ahora = _dateTime.UtcNow;
        var invalidos = resultado.TokensInvalidos.ToHashSet();

        foreach (var dispositivo in dispositivos)
        {
            if (invalidos.Contains(dispositivo.TokenFcm))
                dispositivo.Desactivar();
            else if (resultado.Error is null)
                dispositivo.RegistrarUso(ahora);
        }

        if (resultado.Error is not null)
            mensaje.RegistrarFallo(resultado.Error, ahora);
        else
            mensaje.MarcarEnviado(ahora, resultado.Enviados == 0 ? "Ningún token válido." : null);
    }
}
