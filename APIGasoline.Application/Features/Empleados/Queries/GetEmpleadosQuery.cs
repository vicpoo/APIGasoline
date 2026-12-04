using APIGasoline.Domain.Common;
using APIGasoline.Application.Common.Security;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Features.Empleados.DTOs;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Empleados.Queries;

/// <summary>
/// Lista los empleados no eliminados. Se puede filtrar por empresa.
/// </summary>
public sealed record GetEmpleadosQuery(Guid? EmpresaId = null, int? Pagina = null, int? TamanoPagina = null) : IQuery<PaginaDe<EmpleadoDto>>;

internal sealed class GetEmpleadosQueryHandler : IQueryHandler<GetEmpleadosQuery, PaginaDe<EmpleadoDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IFileStorageService _storage;
    private readonly IUsuarioActual _usuarioActual;

    public GetEmpleadosQueryHandler(IUnitOfWork unitOfWork, IMapper mapper, IFileStorageService storage, IUsuarioActual usuarioActual)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _storage = storage;
        _usuarioActual = usuarioActual;
    }

    public async Task<PaginaDe<EmpleadoDto>> Handle(GetEmpleadosQuery request, CancellationToken cancellationToken)
    {
        var empresaId = await _usuarioActual.ResolverEmpresaAsync(request.EmpresaId, cancellationToken);

        var empleados = await _unitOfWork.Empleados.GetPaginaAsync(Paginacion.Catalogo(request.Pagina, request.TamanoPagina), empresaId, cancellationToken);
        // Fotos firmadas solo de la página que se devuelve
        return empleados.Con(await _mapper.Map<IReadOnlyList<EmpleadoDto>>(empleados.Elementos).ConUrlsAsync(_storage, cancellationToken));
    }
}
