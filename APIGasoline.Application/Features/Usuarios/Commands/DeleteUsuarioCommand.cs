using System;
using System.Collections.Generic;
using System.Text;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Usuarios.Commands;

public sealed record DeleteUsuarioCommand(Guid UsuarioId) : ICommand;

internal sealed class DeleteUsuarioCommandHandler : ICommandHandler<DeleteUsuarioCommand>
{
    private readonly IUnitOfWork _unitOfWork;

    public DeleteUsuarioCommandHandler(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task Handle(DeleteUsuarioCommand request, CancellationToken cancellationToken)
    {
        var usuario = await _unitOfWork.Usuarios.GetByIdAsync(request.UsuarioId, cancellationToken)
            ?? throw new NotFoundException($"No existe un usuario con el id {request.UsuarioId}.");

        if (await _unitOfWork.Empleados.UsuarioAsignadoAsync(usuario.UsuarioId, null, cancellationToken))
            throw new ConflictException("No se puede eliminar el usuario porque está asignado a un empleado.");

        // El historial de auditoría referencia al usuario y no se puede perder
        if (await _unitOfWork.AuditoriaEventos.ExistsByUsuarioAsync(usuario.UsuarioId, cancellationToken))
            throw new ConflictException("No se puede eliminar el usuario porque tiene acciones en el historial de auditoría. Desactívalo en su lugar.");

        // H-32: sus roles se quitan uno por uno (cada uno queda en la auditoría) en lugar de la cascada de la BD
        foreach (var asignacion in await _unitOfWork.UsuarioRoles.GetParaBorrarAsync(usuarioId: usuario.UsuarioId, cancellationToken: cancellationToken))
            _unitOfWork.UsuarioRoles.Remove(asignacion);

        _unitOfWork.Usuarios.Remove(usuario);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}


