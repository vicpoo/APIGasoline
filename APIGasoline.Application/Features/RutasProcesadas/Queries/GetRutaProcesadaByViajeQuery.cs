using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Features.Viajes.Common;
using APIGasoline.Application.Features.RutasProcesadas.DTOs;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.RutasProcesadas.Queries;

/// <summary>
/// Resumen procesado de un viaje. Si el viaje existe pero aún no se procesa
/// (sigue en curso o falló el proceso), responde 404 con un mensaje claro.
/// </summary>
public sealed record GetRutaProcesadaByViajeQuery(Guid ViajeId) : IQuery<RutaProcesadaDto>;

internal sealed class GetRutaProcesadaByViajeQueryHandler : IQueryHandler<GetRutaProcesadaByViajeQuery, RutaProcesadaDto>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IUsuarioActual _usuarioActual;

    public GetRutaProcesadaByViajeQueryHandler(IUnitOfWork unitOfWork, IMapper mapper, IUsuarioActual usuarioActual)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _usuarioActual = usuarioActual;
    }

    public async Task<RutaProcesadaDto> Handle(GetRutaProcesadaByViajeQuery request, CancellationToken cancellationToken)
    {
        var viaje = await _unitOfWork.Viajes.GetByIdAsync(request.ViajeId, cancellationToken)
            ?? throw new NotFoundException($"No existe un viaje con el id {request.ViajeId}.");

        await AccesoViaje.ValidarLecturaDetalleAsync(_usuarioActual, viaje, cancellationToken);

        var ruta = await _unitOfWork.RutasProcesadas.GetByViajeAsync(viaje.ViajeId, cancellationToken)
            ?? throw new NotFoundException(viaje.EstaEnCurso
                ? $"El viaje {viaje.ViajeId} sigue en curso; su ruta se procesa al cerrarlo."
                : $"El viaje {viaje.ViajeId} aún no tiene ruta procesada. Use el endpoint de recalcular.");

        return _mapper.Map<RutaProcesadaDto>(ruta);
    }
}
