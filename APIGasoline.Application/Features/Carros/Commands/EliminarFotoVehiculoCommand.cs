using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Carros.Commands;

/// <summary>
/// Quita la foto del vehículo: limpia la llave en BD y después elimina el archivo.
/// </summary>
public sealed record EliminarFotoVehiculoCommand(Guid CarroId) : ICommand;

internal sealed class EliminarFotoVehiculoCommandHandler : ICommandHandler<EliminarFotoVehiculoCommand>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _dateTime;

    public EliminarFotoVehiculoCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTime)
    {
        _unitOfWork = unitOfWork;
        _dateTime = dateTime;
    }

    public async Task Handle(EliminarFotoVehiculoCommand request, CancellationToken cancellationToken)
    {
        var carro = await _unitOfWork.Carros.GetByIdAsync(request.CarroId, cancellationToken)
            ?? throw new NotFoundException($"No existe un carro con el id {request.CarroId}.");

        if (carro.FotoVehiculo is null)
            throw new NotFoundException("El carro no tiene foto.");

        var foto = carro.FotoVehiculo;

        carro.CambiarFotoVehiculo(null);

        // H-30a: el archivo se borra después del commit, con reintentos (outbox)
        await EliminacionArchivos.ProgramarAsync(_unitOfWork, carro.EmpresaId, carro.CarroId, foto, _dateTime.UtcNow, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
