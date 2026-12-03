using APIGasoline.Application.Features.Viajes.Common;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Features.Viajes.DTOs;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;
using MediatR;
using APIGasoline.Application.Features.RutasProcesadas.Notifications;

namespace APIGasoline.Application.Features.Viajes.Commands;

/// <summary>
/// Finaliza el viaje, calcula la distancia y actualiza el kilometraje del carro.
/// Si el viaje estaba en pausa, la pausa se cierra a la hora de fin.
/// Idempotente (H-01): si el viaje ya está finalizado con la misma fecha de fin y kilometraje (la respuesta
/// anterior se perdió), responde 200 con el viaje sin cambiar nada. Cerrado de otra forma: 409 VIAJE_YA_CERRADO.
/// </summary>
public sealed record FinalizarViajeCommand(
    Guid ViajeId,
    DateTime FechaFin,
    decimal? UbicacionFinLat,
    decimal? UbicacionFinLng,
    decimal KilometrajeFinal) : ICommand<ViajeDto>;

internal sealed class FinalizarViajeCommandHandler : ICommandHandler<FinalizarViajeCommand, ViajeDto>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IFileStorageService _storage;
    private readonly IPublisher _publisher;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IDateTimeProvider _dateTime;

    public FinalizarViajeCommandHandler(
        IUnitOfWork unitOfWork,
        IMapper mapper,
        IFileStorageService storage,
        IPublisher publisher,
        IUsuarioActual usuarioActual,
        IDateTimeProvider dateTime)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _storage = storage;
        _publisher = publisher;
        _usuarioActual = usuarioActual;
        _dateTime = dateTime;
    }

    public async Task<ViajeDto> Handle(FinalizarViajeCommand request, CancellationToken cancellationToken)
    {
        var viaje = await _unitOfWork.Viajes.GetByIdAsync(request.ViajeId, cancellationToken)
            ?? throw new NotFoundException($"No existe un viaje con el id {request.ViajeId}.");

        await AccesoViaje.ValidarOperadorAsync(_usuarioActual, viaje, cancellationToken);

        // Reintento: el cierre ya se guardó pero la respuesta no llegó al teléfono
        if (viaje.YaFinalizadoCon(request.FechaFin, request.KilometrajeFinal))
            return await DtoAsync(viaje, cancellationToken);

        var carro = await _unitOfWork.Carros.GetByIdAsync(viaje.CarroId, cancellationToken)
            ?? throw new NotFoundException($"No existe un carro con el id {viaje.CarroId}.");

        var pausaAbierta = await _unitOfWork.ViajePausas.GetAbiertaByViajeAsync(viaje.ViajeId, cancellationToken);

        viaje.Finalizar(request.FechaFin, request.UbicacionFinLat, request.UbicacionFinLng, request.KilometrajeFinal, pausaAbierta);
        carro.AvanzarKilometraje(request.KilometrajeFinal);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // El viaje ya quedó cerrado; procesar la ruta no puede deshacerlo
        await _publisher.Publish(new RutaViajeModificadaNotification(viaje.ViajeId), cancellationToken);

        return await DtoAsync(viaje, cancellationToken);
    }

    private async Task<ViajeDto> DtoAsync(Domain.Entities.Viaje viaje, CancellationToken cancellationToken)
    {
        var dto = await _mapper.Map<ViajeDto>(viaje).ConUrlsAsync(_storage, cancellationToken);
        return await dto.ConPausasAsync(_unitOfWork, _mapper, _dateTime.UtcNow, cancellationToken);
    }
}
