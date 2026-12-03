using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Features.CentrosCosto.Common;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Features.Viajes.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Features.CargasCombustible.Common;

/// <summary>
/// Validaciones contra el viaje y el carro, compartidas entre Create y Update.
/// </summary>
internal static class CargaCombustibleValidator
{
    public static async Task ValidarAsync(
        ICarroRepository carros,
        ICentroCostoRepository centrosCosto,
        ICargaCombustibleRepository cargas,
        IDateTimeProvider dateTime,
        Viaje viaje,
        CargaCombustible carga,
        CancellationToken cancellationToken)
    {
        if (!VentanaViaje.Contiene(carga.FechaCarga, viaje.FechaInicio, viaje.FechaFin, dateTime.UtcNow))
            throw new BadRequestException("La fecha de carga está fuera del periodo del viaje.");

        // No se pueden cargar más litros de los que caben en el tanque
        var carro = await carros.GetByIdAsync(viaje.CarroId, cancellationToken)
            ?? throw new NotFoundException($"No existe un carro con el id {viaje.CarroId}.");

        if (ReglaCapacidadTanque.Excede(carga.Litros, carro.CapacidadTanque))
            throw new BadRequestException(
                $"Los litros ({carga.Litros}) exceden la capacidad del tanque del carro ({carro.CapacidadTanque}).");

        await CentroCostoValidator.ValidarAsync(centrosCosto, viaje.EmpresaId, carga.CentroCostoId, cancellationToken);

        var excludeId = carga.CargaCombustibleId;

        if (await cargas.ExisteEnFechaAsync(viaje.ViajeId, carga.FechaCarga, excludeId, cancellationToken))
            throw new ConflictException(
                "Ya existe una carga registrada para este viaje en la misma fecha y hora.",
                CodigosConflicto.CargaMismaFecha);
    }
}
