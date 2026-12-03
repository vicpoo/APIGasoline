using APIGasoline.Domain.Common;
using APIGasoline.Application.Features.UsuarioRoles.DTOs;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.UsuarioRoles.Queries;

/// <summary>
/// Lista las asignaciones. Se puede filtrar por usuario, por rol o por ambos.
/// </summary>
public sealed record GetUsuarioRolesQuery(Guid? UsuarioId = null, Guid? RolId = null, int? Pagina = null, int? TamanoPagina = null) : IQuery<PaginaDe<UsuarioRolDto>>;

internal sealed class GetUsuarioRolesQueryHandler : IQueryHandler<GetUsuarioRolesQuery, PaginaDe<UsuarioRolDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public GetUsuarioRolesQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<PaginaDe<UsuarioRolDto>> Handle(GetUsuarioRolesQuery request, CancellationToken cancellationToken)
    {
        var usuarioRoles = await _unitOfWork.UsuarioRoles.GetPaginaAsync(
            Paginacion.Catalogo(request.Pagina, request.TamanoPagina), request.UsuarioId, request.RolId, cancellationToken);
        return usuarioRoles.Con(_mapper.Map<IReadOnlyList<UsuarioRolDto>>(usuarioRoles.Elementos));
    }
}
