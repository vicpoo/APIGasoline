using APIGasoline.Application.Common.Security;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Features.Viajes.Common;
using APIGasoline.Application.Features.Viajes.DTOs;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Viajes.Commands;

/// <summary>
/// Inicia un viaje en línea (botón "Iniciar viaje" de la app).
/// Idempotente: si llega <see cref="ViajeId"/> (UUID generado en el teléfono) y ya existe ese mismo viaje,
/// se regresa el existente en lugar de responder "el carro ya tiene un viaje en curso".
/// </summary>
public sealed record IniciarViajeCommand(
    Guid EmpresaId,
    Guid CarroId,
    Guid? SolicitudReservaId,
    Guid EmpleadoOperadorId,
    DateTime FechaInicio,
    decimal? UbicacionInicioLat,
    decimal? UbicacionInicioLng,
    decimal KilometrajeInicial,
    Guid? CentroCostoId = null,
    Guid? ViajeId = null) : ICommand<ViajeDto>, IRecursoPropio
{
    /// <summary>El operador registra SUS viajes; a nombre de otro, solo con viaje.corregir_cerrado.</summary>
    public bool EsPropio(IUsuarioActual usuario)
        => EmpleadoOperadorId == usuario.EmpleadoId;

    public string PrivilegioParaOtros => Permisos.ViajeCorregirCerrado;
}

internal sealed class IniciarViajeCommandHandler : ICommandHandler<IniciarViajeCommand, ViajeDto>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IFileStorageService _storage;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IDateTimeProvider _dateTime;
    private readonly ViajeValidator _viajeValidator;

    public IniciarViajeCommandHandler(
        IUnitOfWork unitOfWork,
        IMapper mapper,
        IFileStorageService storage,
        IUsuarioActual usuarioActual,
        IDateTimeProvider dateTime,
        ViajeValidator viajeValidator)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _storage = storage;
        _usuarioActual = usuarioActual;
        _dateTime = dateTime;
        _viajeValidator = viajeValidator;
    }

    public async Task<ViajeDto> Handle(IniciarViajeCommand request, CancellationToken cancellationToken)
    {
        // Reintento: el viaje ya se creó pero la respuesta no llegó al teléfono
        if (request.ViajeId is { } viajeId
            && await _unitOfWork.Viajes.GetByIdAsync(viajeId, cancellationToken) is { } existente)
        {
            ReintentoRegistro.ValidarViaje(existente, request.EmpresaId, request.CarroId, request.EmpleadoOperadorId);
            return await ExistenteAsync(existente, cancellationToken);
        }

        // El dominio valida los datos
        var viaje = Viaje.Iniciar(
            request.EmpresaId,
            request.CarroId,
            request.SolicitudReservaId,
            request.EmpleadoOperadorId,
            request.FechaInicio,
            request.UbicacionInicioLat,
            request.UbicacionInicioLng,
            request.KilometrajeInicial,
            request.CentroCostoId,
            request.ViajeId);

        var carro = await _viajeValidator.ValidarInicioEnLineaAsync(viaje, cancellationToken);

        await _unitOfWork.Viajes.AddAsync(viaje, cancellationToken);

        // Otra petición guardó al mismo tiempo (el mismo reintento, u otro viaje en el mismo carro)
        if (!await _unitOfWork.SaveChangesSalvoConcurrenciaAsync(cancellationToken))
            return await ExistenteAsync(await _viajeValidator.ResolverChoqueAlRegistrarAsync(viaje, carro, cancellationToken), cancellationToken);

        return await _mapper.Map<ViajeDto>(viaje).ConUrlsAsync(_storage, cancellationToken);
    }

    /// <summary>Respuesta de un reintento: el viaje como está en el servidor.</summary>
    private async Task<ViajeDto> ExistenteAsync(Viaje existente, CancellationToken cancellationToken)
    {
        await AccesoViaje.ValidarOperadorAsync(_usuarioActual, existente, cancellationToken);

        var dto = await _mapper.Map<ViajeDto>(existente).ConUrlsAsync(_storage, cancellationToken);
        return await dto.ConPausasAsync(_unitOfWork.ViajePausas, _mapper, _dateTime.UtcNow, cancellationToken);
    }
}
