using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Security;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Features.Roles.DTOs;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Roles.Commands;

/// <summary>
/// La empresa del rol no se cambia (un rol global ya asignado no puede volverse exclusivo).
/// </summary>
public sealed record UpdateRolCommand(Guid RolId, string Nombre, string? Descripcion, bool Activo) : ICommand<RolDto>;

internal sealed class UpdateRolCommandHandler : ICommandHandler<UpdateRolCommand, RolDto>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    private readonly IUsuarioActual _usuarioActual;

    public UpdateRolCommandHandler(IUnitOfWork unitOfWork, IMapper mapper, IUsuarioActual usuarioActual)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _usuarioActual = usuarioActual;
    }

    public async Task<RolDto> Handle(UpdateRolCommand request, CancellationToken cancellationToken)
    {
        var rol = await _unitOfWork.Roles.GetByIdAsync(request.RolId, cancellationToken)
            ?? throw new NotFoundException($"No existe un rol con el id {request.RolId}.");

        // Techo de privilegios: no editas (ni reactivas) un rol con privilegios que tú no tienes
        await TechoPrivilegios.ExigirRolAsync(_unitOfWork, _usuarioActual, rol.RolId, cancellationToken);

        // El dominio valida y normaliza los datos
        rol.CambiarNombre(request.Nombre);
        rol.CambiarDescripcion(request.Descripcion);

        if (request.Activo)
            rol.Activar();
        else
            rol.Desactivar();

        if (await _unitOfWork.Roles.NombreExistsAsync(rol.Nombre, rol.EmpresaId, rol.RolId, cancellationToken))
            throw new ConflictException($"Ya existe otro rol con el nombre '{rol.Nombre}' en el mismo ámbito.");

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return _mapper.Map<RolDto>(rol);
    }
}
