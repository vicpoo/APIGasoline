using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Features.Viajes.Common;
using APIGasoline.Application.Features.Viajes.DTOs;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Viajes.Commands;

/// <summary>
/// Reanuda un viaje en pausa (cierra la pausa abierta). Si no se manda fecha, se usa la hora actual.
/// Idempotente (H-05): si la última pausa ya se cerró en esa misma fecha (la respuesta anterior se perdió),
/// responde 200 con el viaje. Sin pausa abierta: 409 NO_EN_PAUSA; viaje cerrado: 409 VIAJE_NO_EN_CURSO.
/// </summary>
public sealed record ReanudarViajeCommand(Guid ViajeId, DateTime? Fecha) : ICommand<ViajeDto>;

internal sealed class ReanudarViajeCommandHandler : ICommandHandler<ReanudarViajeCommand, ViajeDto>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IFileStorageService _storage;
    private readonly IDateTimeProvider _dateTime;
    private readonly IUsuarioActual _usuarioActual;

    public ReanudarViajeCommandHandler(
        IUnitOfWork unitOfWork,
        IMapper mapper,
        IFileStorageService storage,
        IDateTimeProvider dateTime,
        IUsuarioActual usuarioActual)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _storage = storage;
        _dateTime = dateTime;
        _usuarioActual = usuarioActual;
    }

    public async Task<ViajeDto> Handle(ReanudarViajeCommand request, CancellationToken cancellationToken)
    {
        var viaje = await _unitOfWork.Viajes.GetByIdAsync(request.ViajeId, cancellationToken)
            ?? throw new NotFoundException($"No existe un viaje con el id {request.ViajeId}.");

        await AccesoViaje.ValidarOperadorAsync(_usuarioActual, viaje, cancellationToken);

        // La pausa abierta, si hay, es siempre la más reciente
        var ultimaPausa = await _unitOfWork.ViajePausas.GetUltimaByViajeAsync(viaje.ViajeId, cancellationToken);
        var ahora = _dateTime.UtcNow;
        var fecha = request.Fecha ?? ahora;

        // Reintento: la reanudación ya se guardó
        if (!viaje.YaReanudadoCon(ultimaPausa, fecha))
        {
            viaje.Reanudar(ultimaPausa, fecha);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var dto = await _mapper.Map<ViajeDto>(viaje).ConUrlsAsync(_storage, cancellationToken);
        return await dto.ConPausasAsync(_unitOfWork.ViajePausas, _mapper, ahora, cancellationToken);
    }
}
