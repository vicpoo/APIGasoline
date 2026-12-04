using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Security;
using APIGasoline.Application.Features.Sesiones.DTOs;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Sesiones.Queries;

/// <summary>
/// Sesiones abiertas de un usuario. Las propias, o las de cualquiera con usuario.gestionar.
/// </summary>
public sealed record GetSesionesUsuarioQuery(Guid UsuarioId) : IQuery<IReadOnlyList<SesionUsuarioDto>>, IRecursoPropio
{
    public bool EsPropio(IUsuarioActual usuario) => UsuarioId == usuario.UsuarioId;

    public string PrivilegioParaOtros => Permisos.UsuarioGestionar;
}

internal sealed class GetSesionesUsuarioQueryHandler : IQueryHandler<GetSesionesUsuarioQuery, IReadOnlyList<SesionUsuarioDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IDateTimeProvider _dateTime;

    public GetSesionesUsuarioQueryHandler(IUnitOfWork unitOfWork, IUsuarioActual usuarioActual, IDateTimeProvider dateTime)
    {
        _unitOfWork = unitOfWork;
        _usuarioActual = usuarioActual;
        _dateTime = dateTime;
    }

    public async Task<IReadOnlyList<SesionUsuarioDto>> Handle(GetSesionesUsuarioQuery request, CancellationToken cancellationToken)
    {
        // El usuario de otra empresa "no existe" (filtro por empresa). Las sesiones no tienen filtro propio.
        if (request.UsuarioId != _usuarioActual.UsuarioId && !await _unitOfWork.Usuarios.ExistsAsync(request.UsuarioId, cancellationToken))
            throw new NotFoundException($"No existe un usuario con el id {request.UsuarioId}.");

        var sesiones = await _unitOfWork.Sesiones.GetActivasByUsuarioAsync(request.UsuarioId, _dateTime.UtcNow, cancellationToken);
        var sesionActual = _usuarioActual.SesionId;

        return sesiones
            .Select(s => new SesionUsuarioDto(
                s.SesionUsuarioId,
                s.Plataforma,
                s.NombreDispositivo,
                s.Ip,
                s.UserAgent,
                s.FechaCreacion,
                s.FechaUltimoUso,
                s.ExpiraEn,
                s.SesionUsuarioId == sesionActual))
            .ToList();
    }
}
