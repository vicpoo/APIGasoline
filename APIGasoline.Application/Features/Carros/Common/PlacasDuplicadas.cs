using APIGasoline.Application.Common.Exceptions;

namespace APIGasoline.Application.Features.Carros.Common;

/// <summary>
/// 409 PLACAS_DUPLICADAS con el id del carro que ya tiene esas placas en la empresa (H-06): la app puede
/// quedarse con ese carro en lugar de dejar su registro local en "falló el envío".
/// </summary>
internal static class PlacasDuplicadas
{
    public static ConflictException Crear(string mensaje, Guid carroExistenteId)
        => new(mensaje, CodigosConflicto.PlacasDuplicadas, new Dictionary<string, object?> { ["carroId"] = carroExistenteId });
}
