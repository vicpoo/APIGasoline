using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Privilegios.Commands;

public sealed record DeletePrivilegioCommand(Guid PrivilegioId) : ICommand;

internal sealed class DeletePrivilegioCommandHandler : ICommandHandler<DeletePrivilegioCommand>
{
    private readonly IUnitOfWork _unitOfWork;

    public DeletePrivilegioCommandHandler(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task Handle(DeletePrivilegioCommand request, CancellationToken cancellationToken)
    {
        var privilegio = await _unitOfWork.Privilegios.GetByIdAsync(request.PrivilegioId, cancellationToken)
            ?? throw new NotFoundException($"No existe un privilegio con el id {request.PrivilegioId}.");

        // H-32: las asignaciones a roles se borran una por una (quedan en la auditoría), no en cascada
        foreach (var asignacion in await _unitOfWork.RolPrivilegios.GetParaBorrarAsync(privilegioId: privilegio.PrivilegioId, cancellationToken: cancellationToken))
            _unitOfWork.RolPrivilegios.Remove(asignacion);

        _unitOfWork.Privilegios.Remove(privilegio);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
