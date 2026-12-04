using System.Text.Json;
using APIGasoline.Application.Common.Outbox;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Domain.Outbox;

namespace APIGasoline.Application.Features.RutasProcesadas.Common;

/// <summary>
/// H-04: deja programado en el outbox el recálculo de la ruta de un viaje cerrado. Si ya hay uno esperando
/// su turno no agrega otro: los lotes GPS de una misma sincronización se juntan en un solo recálculo, que
/// corre en el worker y no dentro de cada petición HTTP.
/// Se agrega al outbox sin guardar: el handler lo guarda junto con los puntos (todo o nada).
/// </summary>
internal static class ProgramacionRuta
{
    public static async Task ProgramarAsync(IUnitOfWork unitOfWork, Viaje viaje, DateTime ahora, OutboxSettings settings, CancellationToken cancellationToken)
    {
        if (await unitOfWork.OutboxMensajes.ExistePendienteAsync(TiposOutbox.ProcesarRuta, viaje.ViajeId, cancellationToken))
            return;

        var mensaje = OutboxMensaje.Crear(
            viaje.EmpresaId,
            TiposOutbox.ProcesarRuta,
            viaje.ViajeId,
            JsonSerializer.Serialize(new Payload(viaje.ViajeId)),
            ahora,
            ahora.AddSeconds(settings.RetrasoRutaSegundos));

        await unitOfWork.OutboxMensajes.AddAsync(mensaje, cancellationToken);
    }

    public static Guid LeerViajeId(string payload)
        => JsonSerializer.Deserialize<Payload>(payload)?.ViajeId
           ?? throw new InvalidOperationException("El mensaje de ruta no trae el id del viaje.");

    private sealed record Payload(Guid ViajeId);
}
