using APIGasoline.Domain.Common;
using APIGasoline.Application.Features.CentrosCosto.DTOs;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.CentrosCosto.Queries;

/// <summary>
/// Lista los centros de costo. Se puede filtrar por empresa, corporativo y división.
/// </summary>
public sealed record GetCentrosCostoQuery(Guid? EmpresaId = null, Guid? CorporativoId = null, Guid? DivisionId = null, int? Pagina = null, int? TamanoPagina = null) : IQuery<PaginaDe<CentroCostoDto>>;

internal sealed class GetCentrosCostoQueryHandler : IQueryHandler<GetCentrosCostoQuery, PaginaDe<CentroCostoDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public GetCentrosCostoQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<PaginaDe<CentroCostoDto>> Handle(GetCentrosCostoQuery request, CancellationToken cancellationToken)
    {
        var centrosCosto = await _unitOfWork.CentrosCosto.GetPaginaAsync(
            Paginacion.Catalogo(request.Pagina, request.TamanoPagina), request.EmpresaId, request.CorporativoId, request.DivisionId, cancellationToken);
        return centrosCosto.Con(_mapper.Map<IReadOnlyList<CentroCostoDto>>(centrosCosto.Elementos));
    }
}
