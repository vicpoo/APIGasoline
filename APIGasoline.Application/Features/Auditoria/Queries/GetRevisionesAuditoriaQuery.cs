using APIGasoline.Domain.Common;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Features.Auditoria.Common;
using APIGasoline.Application.Features.Auditoria.DTOs;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Auditoria.Queries;

/// <summary>Revisiones de la más reciente a la más antigua. ?abiertas=true para las que siguen sin cerrar.</summary>
public sealed record GetRevisionesAuditoriaQuery(
    Guid? EmpresaId,
    Guid? ViajeId,
    Guid? CarroId,
    EstadoRevision? Estado,
    bool? Abiertas,
    int? Pagina = null,
    int? TamanoPagina = null) : IQuery<PaginaDe<RevisionAuditoriaDto>>;

internal sealed class GetRevisionesAuditoriaQueryHandler : IQueryHandler<GetRevisionesAuditoriaQuery, PaginaDe<RevisionAuditoriaDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IUsuarioActual _usuarioActual;

    public GetRevisionesAuditoriaQueryHandler(IUnitOfWork unitOfWork, IMapper mapper, IUsuarioActual usuarioActual)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _usuarioActual = usuarioActual;
    }

    public async Task<PaginaDe<RevisionAuditoriaDto>> Handle(GetRevisionesAuditoriaQuery request, CancellationToken cancellationToken)
    {
        var empresaId = await PermisosAuditoria.ResolverEmpresaAsync(_usuarioActual, request.EmpresaId, cancellationToken);

        var revisiones = await _unitOfWork.RevisionesAuditoria.GetPaginaAsync(
            new Paginacion(request.Pagina, request.TamanoPagina),
            empresaId,
            request.ViajeId,
            request.CarroId,
            request.Estado,
            request.Abiertas,
            cancellationToken);

        return revisiones.Con(_mapper.Map<IReadOnlyList<RevisionAuditoriaDto>>(revisiones.Elementos));
    }
}
