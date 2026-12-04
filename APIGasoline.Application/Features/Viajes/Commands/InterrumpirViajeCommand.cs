using APIGasoline.Application.Features.Viajes.Common;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Features.Viajes.DTOs;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;
using MediatR;
using APIGasoline.Application.Features.RutasProcesadas.Notifications;

namespace APIGasoline.Application.Features.Viajes.Commands;

/// <summary>
/// Interrumpe el viaje. Si no se manda fecha de fin, se usa la hora actual.
/// Idempotente (H-01): si el viaje ya está interrumpido con el mismo motivo, kilometraje y fecha de fin
/// (la respuesta anterior se perdió), responde 200 con el viaje sin cambiar nada. Cerrado de otra forma:
/// 409 VIAJE_YA_CERRADO.
/// </summary>
public sealed record InterrumpirViajeCommand(
    Guid ViajeId,
    string Motivo,
    DateTime? FechaFin,
    decimal? UbicacionFinLat,
    decimal? UbicacionFinLng,
    decimal? KilometrajeFinal) : ICommand<ViajeDto>;

internal sealed class InterrumpirViajeCommandHandler : ICommandHandler<InterrumpirViajeCommand, ViajeDto>
{
    private readonly IUnidadDeTrabajo _unidad;
    private readonly ICarroRepository _carros;
    private readonly IViajePausaRepository _viajePausas;
    private readonly IViajeRepository _viajes;
    private readonly IMapper _mapper;
    private readonly IFileStorageService _storage;
    private readonly IDateTimeProvider _dateTime;
    private readonly IPublisher _publisher;
    private readonly IUsuarioActual _usuarioActual;

    public InterrumpirViajeCommandHandler(
        IUnidadDeTrabajo unidad,
        ICarroRepository carros,
        IViajePausaRepository viajePausas,
        IViajeRepository viajes,
        IMapper mapper,
        IFileStorageService storage,
        IDateTimeProvider dateTime,
        IPublisher publisher,
        IUsuarioActual usuarioActual)
    {
        _usuarioActual = usuarioActual;
        _unidad = unidad;
        _carros = carros;
        _viajePausas = viajePausas;
        _viajes = viajes;
        _mapper = mapper;
        _storage = storage;
        _dateTime = dateTime;
        _publisher = publisher;
    }

    public async Task<ViajeDto> Handle(InterrumpirViajeCommand request, CancellationToken cancellationToken)
    {
        var viaje = await _viajes.GetByIdAsync(request.ViajeId, cancellationToken)
            ?? throw new NotFoundException($"No existe un viaje con el id {request.ViajeId}.");

        await AccesoViaje.ValidarOperadorAsync(_usuarioActual, viaje, cancellationToken);

        // Reintento: la interrupción ya se guardó pero la respuesta no llegó al teléfono
        if (viaje.YaInterrumpidoCon(request.Motivo, request.FechaFin, request.KilometrajeFinal))
            return await DtoAsync(viaje, cancellationToken);

        var pausaAbierta = await _viajePausas.GetAbiertaByViajeAsync(viaje.ViajeId, cancellationToken);

        // Si estaba en pausa, la pausa se cierra a la hora de fin
        viaje.Interrumpir(
            request.Motivo,
            request.FechaFin ?? _dateTime.UtcNow,
            request.UbicacionFinLat,
            request.UbicacionFinLng,
            request.KilometrajeFinal,
            pausaAbierta);

        if (request.KilometrajeFinal is not null)
        {
            var carro = await _carros.GetByIdAsync(viaje.CarroId, cancellationToken)
                ?? throw new NotFoundException($"No existe un carro con el id {viaje.CarroId}.");

            carro.AvanzarKilometraje(request.KilometrajeFinal.Value);
        }

        await _unidad.SaveChangesAsync(cancellationToken);

        // El viaje ya quedó cerrado; procesar la ruta no puede deshacerlo
        await _publisher.Publish(new RutaViajeModificadaNotification(viaje.ViajeId), cancellationToken);

        return await DtoAsync(viaje, cancellationToken);
    }

    private async Task<ViajeDto> DtoAsync(Domain.Entities.Viaje viaje, CancellationToken cancellationToken)
    {
        var dto = await _mapper.Map<ViajeDto>(viaje).ConUrlsAsync(_storage, cancellationToken);
        return await dto.ConPausasAsync(_viajePausas, _mapper, _dateTime.UtcNow, cancellationToken);
    }
}
