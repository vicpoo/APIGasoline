using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Features.Auth.Common;
using APIGasoline.Application.Features.Auth.DTOs;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Auth.Queries;

/// <summary>
/// Privilegios efectivos del usuario autenticado (el id viene del token).
/// Es más ligero que el perfil: no arma el empleado ni genera URLs de fotos.
/// </summary>
public sealed record GetPrivilegiosUsuarioQuery(Guid UsuarioId) : IQuery<PrivilegiosUsuarioDto>;

internal sealed class GetPrivilegiosUsuarioQueryHandler : IQueryHandler<GetPrivilegiosUsuarioQuery, PrivilegiosUsuarioDto>
{
    private readonly IUsuarioRepository _usuarios;
    private readonly PerfilUsuarioBuilder _perfiles;

    public GetPrivilegiosUsuarioQueryHandler(IUsuarioRepository usuarios, PerfilUsuarioBuilder perfiles)
    {
        _usuarios = usuarios;
        _perfiles = perfiles;
    }

    public async Task<PrivilegiosUsuarioDto> Handle(GetPrivilegiosUsuarioQuery request, CancellationToken cancellationToken)
    {
        var usuario = await _usuarios.GetByIdAsync(request.UsuarioId, cancellationToken)
            ?? throw new UnauthorizedException("El usuario del token ya no existe.");

        var acceso = await _perfiles.CargarAccesoAsync(usuario, cancellationToken);

        return new PrivilegiosUsuarioDto(acceso.Privilegios, acceso.VersionPrivilegios);
    }
}
