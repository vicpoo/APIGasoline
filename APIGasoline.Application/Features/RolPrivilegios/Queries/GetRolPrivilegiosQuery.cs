using APIGasoline.Domain.Common;
using APIGasoline.Application.Features.RolPrivilegios.DTOs;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.RolPrivilegios.Queries;

/// <summary>
/// Lista las asignaciones. Se puede filtrar por rol, por privilegio o por ambos.
/// </summary>
public sealed record GetRolPrivilegiosQuery(Guid? RolId = null, Guid? PrivilegioId = null, int? Pagina = null, int? TamanoPagina = null) : IQuery<PaginaDe<RolPrivilegioDto>>;

internal sealed class GetRolPrivilegiosQueryHandler : IQueryHandler<GetRolPrivilegiosQuery, PaginaDe<RolPrivilegioDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public GetRolPrivilegiosQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<PaginaDe<RolPrivilegioDto>> Handle(GetRolPrivilegiosQuery request, CancellationToken cancellationToken)
    {
        var rolPrivilegios = await _unitOfWork.RolPrivilegios.GetPaginaAsync(
            Paginacion.Catalogo(request.Pagina, request.TamanoPagina), request.RolId, request.PrivilegioId, cancellationToken);
        return rolPrivilegios.Con(_mapper.Map<IReadOnlyList<RolPrivilegioDto>>(rolPrivilegios.Elementos));
    }
}
