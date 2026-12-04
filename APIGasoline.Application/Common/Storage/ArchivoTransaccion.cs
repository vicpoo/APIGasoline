using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Models;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Common.Storage;

/// <summary>
/// Coordina el almacenamiento de archivos con la transacción del Unit of Work.
///
/// MinIO no participa en la transacción de la BD, por eso se usa compensación:
///   1. Se sube el archivo.
///   2. Se ejecutan los cambios en BD dentro de una transacción (EjecutarEnTransaccionAsync).
///   3. Si algo falla: la transacción se deshace y se elimina el archivo recién subido.
/// Así nunca queda en la BD una llave que apunte a un archivo inexistente.
/// </summary>
internal static class ArchivoTransaccion
{
    public static async Task SubirYGuardarAsync(
        IUnidadDeTrabajo unitOfWork,
        IFileStorageService storage,
        ArchivoEntrada archivo,
        string llave,
        Func<CancellationToken, Task> cambiosEnBaseDeDatos,
        CancellationToken cancellationToken)
    {
        await storage.SubirAsync(archivo, llave, cancellationToken);

        try
        {
            await unitOfWork.EjecutarEnTransaccionAsync(cambiosEnBaseDeDatos, cancellationToken);
        }
        catch
        {
            // La transacción ya se deshizo; el archivo subido se quita (la limpieza no depende del cliente)
            await storage.IntentarEliminarAsync(llave);
            throw;
        }
    }
}
