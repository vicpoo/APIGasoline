using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Carros.Commands;

public sealed record DeleteCarroCommand(Guid CarroId) : ICommand;

internal sealed class DeleteCarroCommandHandler : ICommandHandler<DeleteCarroCommand>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _dateTime;

    public DeleteCarroCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTime)
    {
        _unitOfWork = unitOfWork;
        _dateTime = dateTime;
    }

    public async Task Handle(DeleteCarroCommand request, CancellationToken cancellationToken)
    {
        var carro = await _unitOfWork.Carros.GetByIdAsync(request.CarroId, cancellationToken)
            ?? throw new NotFoundException($"No existe un carro con el id {request.CarroId}.");

        if (await _unitOfWork.SolicitudesReserva.ExistsByCarroAsync(carro.CarroId, cancellationToken))
            throw new ConflictException("No se puede eliminar el carro porque tiene solicitudes de reserva registradas.");

        if (await _unitOfWork.Viajes.ExistsByCarroAsync(carro.CarroId, cancellationToken))
            throw new ConflictException("No se puede eliminar el carro porque tiene viajes registrados.");

        if (await _unitOfWork.RevisionesAuditoria.ExistsByCarroAsync(carro.CarroId, cancellationToken))
            throw new ConflictException("No se puede eliminar el carro porque tiene revisiones de auditoría.");

        if (await _unitOfWork.CambiosEstatusCarro.ExistsByCarroAsync(carro.CarroId, cancellationToken))
            throw new ConflictException("No se puede eliminar el carro porque tiene historial de cambios de estatus.");

        var foto = carro.FotoVehiculo;

        _unitOfWork.Carros.Remove(carro);

        // H-30a: la foto se borra después del commit, con reintentos (outbox)
        await EliminacionArchivos.ProgramarAsync(_unitOfWork, carro.EmpresaId, carro.CarroId, foto, _dateTime.UtcNow, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
