using APIGasoline.Application.Common.Auditoria;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Models;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Features.CargasCombustible.Common;
using APIGasoline.Application.Features.CargasCombustible.DTOs;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Features.CargasCombustible.Notifications;
using APIGasoline.Application.Common.Messaging;
using MediatR;
using APIGasoline.Application.Features.RutasProcesadas.Notifications;

namespace APIGasoline.Application.Features.CargasCombustible.Commands;

/// <summary>
/// Corrige los datos de una carga. No se puede mover a otro viaje.
/// Si se manda <see cref="NuevaFotoComprobante"/>, reemplaza el comprobante; si es null, se conserva el actual.
/// Es una corrección: el motivo es obligatorio, se aplican las reglas de <see cref="ReglasCorreccion"/>,
/// la carga queda marcada como corregida y el valor anterior se conserva en auditoria_evento.
/// </summary>
public sealed record UpdateCargaCombustibleCommand(
    Guid CargaCombustibleId,
    decimal Litros,
    decimal? Monto,
    ArchivoEntrada? NuevaFotoComprobante,
    DateTime FechaCarga,
    decimal? UbicacionLat,
    decimal? UbicacionLng,
    string? Motivo,
    /// <summary>null = conservar el centro de costos actual.</summary>
    Guid? CentroCostoId = null) : ICommand<CargaCombustibleDto>;

internal sealed class UpdateCargaCombustibleCommandHandler : ICommandHandler<UpdateCargaCombustibleCommand, CargaCombustibleDto>
{
    private readonly IUnidadDeTrabajo _unidad;
    private readonly ICargaCombustibleRepository _cargas;
    private readonly ICarroRepository _carros;
    private readonly ICentroCostoRepository _centrosCosto;
    private readonly IViajeRepository _viajes;
    private readonly IMapper _mapper;
    private readonly IDateTimeProvider _dateTime;
    private readonly IFileStorageService _storage;
    private readonly IPublisher _publisher;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IContextoAuditoria _auditoria;

    public UpdateCargaCombustibleCommandHandler(
        IUnidadDeTrabajo unidad,
        ICargaCombustibleRepository cargas,
        ICarroRepository carros,
        ICentroCostoRepository centrosCosto,
        IViajeRepository viajes,
        IMapper mapper,
        IDateTimeProvider dateTime,
        IFileStorageService storage,
        IPublisher publisher,
        IUsuarioActual usuarioActual,
        IContextoAuditoria auditoria)
    {
        _unidad = unidad;
        _cargas = cargas;
        _carros = carros;
        _centrosCosto = centrosCosto;
        _viajes = viajes;
        _mapper = mapper;
        _dateTime = dateTime;
        _storage = storage;
        _publisher = publisher;
        _usuarioActual = usuarioActual;
        _auditoria = auditoria;
    }

    public async Task<CargaCombustibleDto> Handle(UpdateCargaCombustibleCommand request, CancellationToken cancellationToken)
    {
        // Si viene archivo nuevo, se valida antes de tocar la BD
        var extension = request.NuevaFotoComprobante is null
            ? null
            : await ArchivoValidator.ValidarAsync(request.NuevaFotoComprobante, TiposArchivo.Imagenes, "el comprobante", cancellationToken);

        var carga = await _cargas.GetByIdAsync(request.CargaCombustibleId, cancellationToken)
            ?? throw new NotFoundException($"No existe una carga de combustible con el id {request.CargaCombustibleId}.");

        var viaje = await _viajes.GetByIdAsync(carga.ViajeId, cancellationToken)
            ?? throw new NotFoundException($"No existe un viaje con el id {carga.ViajeId}.");

        // Quién puede corregir y con qué motivo
        var motivo = await ReglasCorreccion.ValidarAsync(_usuarioActual, viaje, request.Motivo, cancellationToken);

        var comprobanteAnterior = carga.FotoComprobante;
        var llave = extension is null
            ? comprobanteAnterior
            : LlavesArchivo.ComprobanteCarga(carga.EmpresaId, carga.ViajeId, carga.CargaCombustibleId, extension, Guid.NewGuid());

        // El dominio valida los datos
        carga.CambiarDatos(
            request.Litros,
            request.Monto,
            llave,
            request.FechaCarga,
            request.UbicacionLat,
            request.UbicacionLng);

        if (request.CentroCostoId is not null)
            carga.CambiarCentroCosto(request.CentroCostoId);

        await CargaCombustibleValidator.ValidarAsync(_carros, _centrosCosto, _cargas, _dateTime, viaje, carga, cancellationToken);

        carga.MarcarCorregida();

        if (request.NuevaFotoComprobante is not null)
            carga.MarcarComprobanteSubido(_dateTime.UtcNow);

        // El interceptor guarda el valor anterior y el nuevo con esta acción y motivo
        _auditoria.Registrar(carga.CargaCombustibleId, AccionAuditoria.Corregir, motivo);

        if (request.NuevaFotoComprobante is null)
        {
            // Sin archivo nuevo: solo cambios en BD
            await _unidad.SaveChangesAsync(cancellationToken);
        }
        else
        {
            // Con archivo nuevo: subir + guardar en transacción (con compensación si falla)
            await ArchivoTransaccion.SubirYGuardarAsync(_unidad, _storage, request.NuevaFotoComprobante, llave,
                _ => Task.CompletedTask, // los cambios ya están en la entidad; el Commit hace SaveChanges
                cancellationToken);

            // El comprobante anterior NO se borra: es evidencia y su llave queda en el historial de auditoría
        }

        // Los litros cambian el rendimiento km/L de un viaje ya cerrado
        // (con el viaje cerrado, esta notificación también completa la ubicación si faltó)
        if (!viaje.EstaEnCurso)
            await _publisher.Publish(new RutaViajeModificadaNotification(viaje.ViajeId), cancellationToken);
        // Se corrigió sin ubicación: se ubica con el punto de la ruta más cercano a su hora
        else if (carga.UbicacionLat is null)
            await _publisher.Publish(new UbicacionCargasPendienteNotification(viaje.ViajeId), cancellationToken);

        return await _mapper.Map<CargaCombustibleDto>(carga).ConUrlsAsync(_storage, cancellationToken);
    }
}
