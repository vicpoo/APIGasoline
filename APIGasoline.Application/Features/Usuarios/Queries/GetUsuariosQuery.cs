using APIGasoline.Application.Common.Messaging;
using APIGasoline.Application.Features.Usuarios.DTOs;
using APIGasoline.Domain.Common;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Features.Usuarios.Queries;

/// <summary>
/// H-24: el listado de usuarios pagina y lee solo las columnas que muestra (antes cargaba las
/// entidades completas, con el hash de la contraseña, y mapeaba después).
/// </summary>
public sealed record GetUsuariosQuery(int? Pagina = null, int? TamanoPagina = null) : IQuery<PaginaDe<UsuarioDto>>;

internal sealed class GetUsuariosQueryHandler : IQueryHandler<GetUsuariosQuery, PaginaDe<UsuarioDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetUsuariosQueryHandler(IUnitOfWork unitOfWork) => _unitOfWork = unitOfWork;

    public async Task<PaginaDe<UsuarioDto>> Handle(GetUsuariosQuery request, CancellationToken cancellationToken)
    {
        var usuarios = await _unitOfWork.Usuarios.GetPaginaAsync(Paginacion.Catalogo(request.Pagina, request.TamanoPagina), cancellationToken);

        return usuarios.Con<UsuarioDto>(usuarios.Elementos
            .Select(u => new UsuarioDto(u.UsuarioId, u.Email, u.Estado, u.FechaRegistro, u.EmpresaId))
            .ToList());
    }
}
