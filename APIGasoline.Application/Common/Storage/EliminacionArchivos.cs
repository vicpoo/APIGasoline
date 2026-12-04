using System.Text.Json;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Domain.Outbox;

namespace APIGasoline.Application.Common.Storage;

/// <summary>
/// H-30a: programa en el outbox el borrado de un archivo que la BD deja de usar. Se agrega sin guardar:
/// el handler lo guarda junto con el cambio (todo o nada). El worker lo borra después del commit y, si
/// MinIO falla, lo reintenta con espera creciente. Antes de borrar revisa que ninguna fila lo use.
/// </summary>
internal static class EliminacionArchivos
{
    public static async Task ProgramarAsync(
        IUnitOfWork unitOfWork,
        Guid empresaId,
        Guid agregadoId,
        string? llave,
        DateTime ahora,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(llave))
            return;

        var mensaje = OutboxMensaje.Crear(
            empresaId,
            TiposOutbox.EliminarArchivo,
            agregadoId,
            JsonSerializer.Serialize(new Payload(llave)),
            ahora);

        await unitOfWork.OutboxMensajes.AddAsync(mensaje, cancellationToken);
    }

    public static string LeerLlave(string payload)
        => JsonSerializer.Deserialize<Payload>(payload)?.Llave
           ?? throw new InvalidOperationException("El mensaje de borrado no trae la llave del archivo.");

    private sealed record Payload(string Llave);
}
