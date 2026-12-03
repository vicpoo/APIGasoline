using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Security;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Roles.Commands;

public sealed record DeleteRolCommand(Guid RolId) : ICommand;

internal sealed class DeleteRolCommandHandler : ICommandHandler<DeleteRolCommand>
{
    private readonly IUnitOfWork _unitOfWork;

    private readonly IUsuarioActual _usuarioActual;

    public DeleteRolCommandHandler(IUnitOfWork unitOfWork, IUsuarioActual usuarioActual)
    {
        _unitOfWork = unitOfWork;
        _usuarioActual = usuarioActual;
    }

    public async Task Handle(DeleteRolCommand request, CancellationToken cancellationToken)
    {
        var rol = await _unitOfWork.Roles.GetByIdAsync(request.RolId, cancellationToken)
            ?? throw new NotFoundException($"No existe un rol con el id {request.RolId}.");

        // Techo de privilegios: no borras un rol con privilegios que tú no tienes
        await TechoPrivilegios.ExigirRolAsync(_unitOfWork, _usuarioActual, rol.RolId, cancellationToken);

        // H-32: las asignaciones y los privilegios del rol se borran uno por uno (cada uno queda en la
        // auditoría); antes la BD los borraba en cascada sin dejar rastro
        foreach (var asignacion in await _unitOfWork.UsuarioRoles.GetParaBorrarAsync(rolId: rol.RolId, cancellationToken: cancellationToken))
            _unitOfWork.UsuarioRoles.Remove(asignacion);

        foreach (var privilegio in await _unitOfWork.RolPrivilegios.GetParaBorrarAsync(rolId: rol.RolId, cancellationToken: cancellationToken))
            _unitOfWork.RolPrivilegios.Remove(privilegio);

        _unitOfWork.Roles.Remove(rol);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
