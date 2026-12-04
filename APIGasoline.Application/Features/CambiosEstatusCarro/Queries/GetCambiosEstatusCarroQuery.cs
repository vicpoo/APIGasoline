using APIGasoline.Domain.Common;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Features.CambiosEstatusCarro.DTOs;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.CambiosEstatusCarro.Queries;

/// <summary>
/// Historial del más reciente al más antiguo. Filtros opcionales: empresa, carro y fechas.
/// </summary>
public sealed record GetCambiosEstatusCarroQuery(
    Guid? EmpresaId = null,
    Guid? CarroId = null,
    DateTime? Desde = null,
    DateTime? Hasta = null,
    int? Pagina = null,
    int? TamanoPagina = null) : IQuery<PaginaDe<CambioEstatusCarroDto>>;

internal sealed class GetCambiosEstatusCarroQueryHandler : IQueryHandler<GetCambiosEstatusCarroQuery, PaginaDe<CambioEstatusCarroDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IFileStorageService _storage;

    public GetCambiosEstatusCarroQueryHandler(IUnitOfWork unitOfWork, IMapper mapper, IFileStorageService storage)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _storage = storage;
    }

    public async Task<PaginaDe<CambioEstatusCarroDto>> Handle(GetCambiosEstatusCarroQuery request, CancellationToken cancellationToken)
    {
        // H-24: antes devolvía todo el historial, con una URL firmada por fila
        var cambios = await _unitOfWork.CambiosEstatusCarro.GetPaginaAsync(
            new Paginacion(request.Pagina, request.TamanoPagina),
            request.EmpresaId, request.CarroId, request.Desde, request.Hasta, cancellationToken);

        return cambios.Con(await _mapper.Map<IReadOnlyList<CambioEstatusCarroDto>>(cambios.Elementos).ConUrlsAsync(_storage, cancellationToken));
    }
}
