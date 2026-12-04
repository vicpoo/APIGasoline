using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Features.Auth.Common;
using APIGasoline.Application.Features.Auth.DTOs;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Auth.Queries;

/// <summary>
/// Perfil del usuario autenticado (el id viene del token).
/// </summary>
public sealed record GetPerfilQuery(Guid UsuarioId) : IQuery<PerfilUsuarioDto>;

internal sealed class GetPerfilQueryHandler : IQueryHandler<GetPerfilQuery, PerfilUsuarioDto>
{
    private readonly IUsuarioRepository _usuarios;
    private readonly PerfilUsuarioBuilder _perfiles;

    public GetPerfilQueryHandler(IUsuarioRepository usuarios, PerfilUsuarioBuilder perfiles)
    {
        _usuarios = usuarios;
        _perfiles = perfiles;
    }

    public async Task<PerfilUsuarioDto> Handle(GetPerfilQuery request, CancellationToken cancellationToken)
    {
        var usuario = await _usuarios.GetByIdAsync(request.UsuarioId, cancellationToken)
            ?? throw new UnauthorizedException("El usuario del token ya no existe.");

        var (perfil, _) = await _perfiles.ConstruirAsync(usuario, cancellationToken);
        return perfil;
    }
}
