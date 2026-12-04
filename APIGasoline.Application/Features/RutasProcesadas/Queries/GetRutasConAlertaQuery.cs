using APIGasoline.Domain.Common;
using APIGasoline.Application.Features.RutasProcesadas.DTOs;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.RutasProcesadas.Queries;

/// <summary>
/// Viajes cuyo kilometraje declarado no cuadra con el GPS (posible fraude o error de captura).
/// </summary>
public sealed record GetRutasConAlertaQuery(Guid? EmpresaId = null, int? Pagina = null, int? TamanoPagina = null) : IQuery<PaginaDe<RutaProcesadaDto>>;

internal sealed class GetRutasConAlertaQueryHandler : IQueryHandler<GetRutasConAlertaQuery, PaginaDe<RutaProcesadaDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public GetRutasConAlertaQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<PaginaDe<RutaProcesadaDto>> Handle(GetRutasConAlertaQuery request, CancellationToken cancellationToken)
    {
        var rutas = await _unitOfWork.RutasProcesadas.GetConAlertaAsync(new Paginacion(request.Pagina, request.TamanoPagina), request.EmpresaId, cancellationToken);
        return rutas.Con(_mapper.Map<IReadOnlyList<RutaProcesadaDto>>(rutas.Elementos));
    }
}
