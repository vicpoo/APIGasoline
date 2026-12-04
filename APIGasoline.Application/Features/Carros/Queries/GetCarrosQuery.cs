using APIGasoline.Domain.Common;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Features.Carros.DTOs;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Carros.Queries;

/// <summary>
/// Lista los carros. Se puede filtrar por empresa, por estado o por ambos.
/// </summary>
public sealed record GetCarrosQuery(Guid? EmpresaId = null, EstadoCarro? Estado = null, int? Pagina = null, int? TamanoPagina = null) : IQuery<PaginaDe<CarroDto>>;

internal sealed class GetCarrosQueryHandler : IQueryHandler<GetCarrosQuery, PaginaDe<CarroDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IFileStorageService _storage;

    public GetCarrosQueryHandler(IUnitOfWork unitOfWork, IMapper mapper, IFileStorageService storage)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _storage = storage;
    }

    public async Task<PaginaDe<CarroDto>> Handle(GetCarrosQuery request, CancellationToken cancellationToken)
    {
        var pagina = await _unitOfWork.Carros.GetPaginaAsync(
            new Paginacion(request.Pagina, request.TamanoPagina), request.EmpresaId, request.Estado, cancellationToken);

        // Fotos firmadas solo de la página que se devuelve
        return pagina.Con(await _mapper.Map<IReadOnlyList<CarroDto>>(pagina.Elementos).ConUrlsAsync(_storage, cancellationToken));
    }
}
