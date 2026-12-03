using APIGasoline.Application.Common.Security;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Features.CambiosEstatusCarro.DTOs;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;
using APIGasoline.Application.Common.Outbox;

namespace APIGasoline.Application.Features.CambiosEstatusCarro.Commands;

/// <summary>
/// Cambio manual del estatus de un carro (ej. mandarlo a mantenimiento o regresarlo a disponible).
/// Cambia el carro y registra la bitácora en un solo SaveChanges.
/// Si se indica un viaje afectado que está en curso, el viaje se interrumpe.
/// Si el operador que tiene el carro lo manda a mantenimiento (HU-EST-02), se avisa a los confirmadores.
/// <see cref="TipoMotivo"/> clasifica el cambio: falla_mecanica y choque_o_golpe forman el registro de percances.
/// La foto de evidencia se sube aparte (SubirFotoEvidenciaCommand).
/// Quien hace el cambio es el empleado del token (F008).
/// </summary>
public sealed record CambiarEstatusCarroCommand(
    Guid CarroId,
    EstadoCarro EstatusNuevo,
    string? Motivo,
    Guid? ViajeAfectadoId,
    DateTime? FechaCambio,
    TipoMotivoCambio? TipoMotivo) : ICommand<CambioEstatusCarroDto>;

internal sealed class CambiarEstatusCarroCommandHandler : ICommandHandler<CambiarEstatusCarroCommand, CambioEstatusCarroDto>
{
    private readonly IUnidadDeTrabajo _unidad;
    private readonly ICambioEstatusCarroRepository _cambiosEstatus;
    private readonly ICarroRepository _carros;
    private readonly IEmpleadoRepository _empleados;
    private readonly ISolicitudReservaRepository _solicitudes;
    private readonly IViajePausaRepository _viajePausas;
    private readonly IViajeRepository _viajes;
    private readonly IMapper _mapper;
    private readonly IFileStorageService _storage;
    private readonly IDateTimeProvider _dateTime;
    private readonly NotificadorPush _notificador;
    private readonly IUsuarioActual _usuarioActual;

    public CambiarEstatusCarroCommandHandler(IUnidadDeTrabajo unidad, ICambioEstatusCarroRepository cambiosEstatus, ICarroRepository carros, IEmpleadoRepository empleados, ISolicitudReservaRepository solicitudes, IViajePausaRepository viajePausas, IViajeRepository viajes, IMapper mapper, IFileStorageService storage, IDateTimeProvider dateTime, NotificadorPush notificador, IUsuarioActual usuarioActual)
    {
        _usuarioActual = usuarioActual;
        _unidad = unidad;
        _cambiosEstatus = cambiosEstatus;
        _carros = carros;
        _empleados = empleados;
        _solicitudes = solicitudes;
        _viajePausas = viajePausas;
        _viajes = viajes;
        _mapper = mapper;
        _storage = storage;
        _dateTime = dateTime;
        _notificador = notificador;
    }

    public async Task<CambioEstatusCarroDto> Handle(CambiarEstatusCarroCommand request, CancellationToken cancellationToken)
    {
        var (carro, empleado, viajeAfectado) = await ValidarPrecondicionesAsync(request, cancellationToken);

        // El dominio valida la transición, cambia el carro y crea el registro
        var cambio = CambioEstatusCarro.Registrar(
            carro,
            empleado.EmpleadoId,
            request.EstatusNuevo,
            request.Motivo,
            request.ViajeAfectadoId,
            request.FechaCambio,
            request.TipoMotivo);

        await InterrumpirViajeAfectadoAsync(viajeAfectado, cambio, request.FechaCambio, cancellationToken);

        // Quién tiene el carro asignado (reserva aprobada vigente), para avisarle
        var reservaVigente = await _solicitudes.GetAprobadaByCarroAsync(carro.CarroId, cancellationToken);

        // Primero se guarda el cambio (para tener su id) y luego las notificaciones que lo referencian
        await _unidad.EjecutarEnTransaccionAsync(async ct =>
        {
            await _cambiosEstatus.AddAsync(cambio, ct);
            await _unidad.SaveChangesAsync(ct);

            await NotificarCambioAsync(carro, empleado, cambio, reservaVigente, ct);
        }, cancellationToken);

        return await _mapper.Map<CambioEstatusCarroDto>(cambio).ConUrlsAsync(_storage, cancellationToken);
    }

    /// <summary>
    /// Reglas contra otras entidades antes de cambiar el estatus: el carro y el empleado del token existen y
    /// son de la misma empresa, "ocupado" no se asigna a mano, un carro asignado no pasa a disponible aquí,
    /// y el viaje afectado (si se indica) es de ese carro. Mandar a mantenimiento un carro con viaje en curso
    /// exige indicar el viaje para interrumpirlo.
    /// </summary>
    private async Task<(Carro Carro, Empleado Empleado, Viaje? ViajeAfectado)> ValidarPrecondicionesAsync(
        CambiarEstatusCarroCommand request,
        CancellationToken cancellationToken)
    {
        // "Ocupado" solo lo asigna el flujo de aprobación de reservas
        if (request.EstatusNuevo == EstadoCarro.Ocupado)
            throw new BadRequestException("El estatus 'ocupado' se asigna al aprobar una solicitud de reserva.");

        var carro = await _carros.GetByIdAsync(request.CarroId, cancellationToken)
            ?? throw new NotFoundException($"No existe un carro con el id {request.CarroId}.");

        var empleadoId = _usuarioActual.EmpleadoActor("cambiar el estatus de un carro");
        var empleado = await _empleados.GetByIdAsync(empleadoId, cancellationToken)
            ?? throw new NotFoundException($"No existe un empleado con el id {empleadoId}.");

        if (empleado.EmpresaId != carro.EmpresaId)
            throw new BadRequestException($"El empleado {empleado.EmpleadoId} no pertenece a la empresa del carro.");

        // Un carro ocupado tiene una reserva aprobada: pasarlo a "disponible" aquí dejaría la reserva
        // abierta (el empleado lo seguiría viendo como suyo). Se libera con "Dejar carro" o "Desvincular".
        if (request.EstatusNuevo == EstadoCarro.Disponible && carro.Estado == EstadoCarro.Ocupado)
            throw new ConflictException(
                "El carro está asignado a un empleado. Para liberarlo, desvincúlalo desde Asignaciones o que el empleado use \"Dejar carro\".");

        if (request.ViajeAfectadoId is null)
        {
            if (request.EstatusNuevo == EstadoCarro.EnMantenimiento
                && await _viajes.ExisteEnCursoPorCarroAsync(carro.CarroId, cancellationToken))
            {
                throw new ConflictException("El carro tiene un viaje en curso. Indica el viaje afectado para interrumpirlo.");
            }

            return (carro, empleado, null);
        }

        var viajeAfectado = await _viajes.GetByIdAsync(request.ViajeAfectadoId.Value, cancellationToken)
            ?? throw new NotFoundException($"No existe un viaje con el id {request.ViajeAfectadoId}.");

        if (viajeAfectado.CarroId != carro.CarroId)
            throw new BadRequestException($"El viaje {viajeAfectado.ViajeId} no corresponde al carro {carro.CarroId}.");

        return (carro, empleado, viajeAfectado);
    }

    /// <summary>Si el viaje afectado sigue en curso se interrumpe; si estaba en pausa, la pausa se cierra a la misma hora.</summary>
    private async Task InterrumpirViajeAfectadoAsync(Viaje? viajeAfectado, CambioEstatusCarro cambio, DateTime? fechaCambio, CancellationToken cancellationToken)
    {
        if (viajeAfectado is not { EstaEnCurso: true })
            return;

        var pausaAbierta = await _viajePausas.GetAbiertaByViajeAsync(viajeAfectado.ViajeId, cancellationToken);

        viajeAfectado.Interrumpir(
            cambio.Motivo ?? $"El carro cambió a estatus {cambio.EstatusNuevo}.",
            fechaCambio ?? _dateTime.UtcNow,
            null,
            null,
            null,
            pausaAbierta);
    }

    /// <summary>
    /// Avisos del cambio:
    /// - Al empleado que tiene el carro asignado, si el cambio lo hizo otra persona.
    /// - HU-EST-02: si quien lo tiene lo manda a mantenimiento (reporta una falla), a los confirmadores.
    /// </summary>
    private async Task NotificarCambioAsync(
        Carro carro,
        Empleado empleado,
        CambioEstatusCarro cambio,
        SolicitudReserva? reservaVigente,
        CancellationToken cancellationToken)
    {
        if (reservaVigente is null)
            return;

        if (reservaVigente.EmpleadoSolicitanteId != empleado.EmpleadoId)
        {
            await _notificador.AgregarAsync(Notificacion.Crear(
                carro.EmpresaId,
                reservaVigente.EmpleadoSolicitanteId,
                TipoNotificacion.CambioEstatusForzado,
                cambio.CambioEstatusCarroId,
                $"El carro {carro.Placas} cambió a {cambio.EstatusNuevo}. Motivo: {cambio.Motivo ?? "sin motivo"}"), cancellationToken);
            return;
        }

        if (cambio.EstatusNuevo != EstadoCarro.EnMantenimiento)
            return;

        var confirmadores = await _empleados.GetIdsConPrivilegioAsync(carro.EmpresaId, Permisos.SolicitudAprobar, cancellationToken);

        var avisos = confirmadores
            .Where(id => id != empleado.EmpleadoId)
            .Select(id => Notificacion.Crear(
                carro.EmpresaId,
                id,
                TipoNotificacion.ReporteMantenimiento,
                cambio.CambioEstatusCarroId,
                $"{empleado.NombreCompleto} reportó el carro {carro.Placas} a mantenimiento. Motivo: {cambio.Motivo}"));

        await _notificador.AgregarAsync(avisos, cancellationToken);
    }
}
