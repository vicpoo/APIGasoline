using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Security;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Features.SolicitudesReserva.Common;
using APIGasoline.Application.Features.SolicitudesReserva.DTOs;
using APIGasoline.Application.Features.Viajes.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;
using MediatR;
using APIGasoline.Application.Common.Outbox;

namespace APIGasoline.Application.Features.SolicitudesReserva.Commands;

/// <param name="Motivo">v8. Para qué necesita el carro (obligatorio, máx. 255).</param>
/// <param name="SolicitudReservaId">
/// H-06: UUID generado en el teléfono (opcional). Si ya existe esa misma solicitud (la respuesta anterior se
/// perdió), se regresa en lugar de responder 409; si el id es de otra solicitud, 409 ID_DUPLICADO.
/// </param>
public sealed record CreateSolicitudReservaCommand(Guid EmpresaId, Guid CarroId, Guid EmpleadoSolicitanteId, string Motivo, Guid? SolicitudReservaId = null) : ICommand<SolicitudReservaDto>, IRecursoPropio
{
    /// <summary>Cada quien solicita para sí mismo; a nombre de otro, solo con solicitud.aprobar.</summary>
    public bool EsPropio(IUsuarioActual usuario)
        => EmpleadoSolicitanteId == usuario.EmpleadoId;

    public string PrivilegioParaOtros => Permisos.SolicitudAprobar;
}

internal sealed class CreateSolicitudReservaCommandHandler : ICommandHandler<CreateSolicitudReservaCommand, SolicitudReservaDto>
{
    private readonly IUnidadDeTrabajo _unidad;
    private readonly ICarroRepository _carros;
    private readonly IEmpleadoRepository _empleados;
    private readonly IEmpresaRepository _empresas;
    private readonly ISolicitudReservaRepository _solicitudes;
    private readonly IMapper _mapper;
    private readonly NotificadorPush _notificador;
    private readonly IFileStorageService _storage;

    public CreateSolicitudReservaCommandHandler(IUnidadDeTrabajo unidad, ICarroRepository carros, IEmpleadoRepository empleados, IEmpresaRepository empresas, ISolicitudReservaRepository solicitudes, IMapper mapper, NotificadorPush notificador, IFileStorageService storage)
    {
        _unidad = unidad;
        _carros = carros;
        _empleados = empleados;
        _empresas = empresas;
        _solicitudes = solicitudes;
        _mapper = mapper;
        _notificador = notificador;
        _storage = storage;
    }

    public async Task<SolicitudReservaDto> Handle(CreateSolicitudReservaCommand request, CancellationToken cancellationToken)
    {
        // Reintento: la solicitud ya se creó pero la respuesta no llegó al teléfono
        if (request.SolicitudReservaId is { } solicitudId
            && await _solicitudes.GetByIdAsync(solicitudId, cancellationToken) is { } existente)
        {
            ReintentoRegistro.ValidarSolicitud(existente, request.EmpresaId, request.CarroId, request.EmpleadoSolicitanteId);
            return await _mapper.Map<SolicitudReservaDto>(existente).ConDatosAsync(_empleados, _carros, _storage, cancellationToken);
        }

        // El dominio valida los datos
        var solicitud = SolicitudReserva.Crear(request.EmpresaId, request.CarroId, request.EmpleadoSolicitanteId, request.Motivo, request.SolicitudReservaId);

        if (!await _empresas.ExistsAsync(solicitud.EmpresaId, cancellationToken))
            throw new NotFoundException($"No existe una empresa con el id {solicitud.EmpresaId}.");

        var carro = await _carros.GetByIdAsync(solicitud.CarroId, cancellationToken)
            ?? throw new NotFoundException($"No existe un carro con el id {solicitud.CarroId}.");

        if (carro.EmpresaId != solicitud.EmpresaId)
            throw new BadRequestException($"El carro {carro.CarroId} no pertenece a la empresa {solicitud.EmpresaId}.");

        if (carro.DadoDeBaja)
            throw new ConflictException($"El carro {carro.CarroId} está dado de baja.");

        if (carro.Estado == EstadoCarro.EnMantenimiento)
            throw new ConflictException($"El carro {carro.CarroId} está en mantenimiento.");

        if (carro.Estado == EstadoCarro.Ocupado)
            throw new ConflictException($"El carro {carro.CarroId} está ocupado.");

        var solicitante = await _empleados.GetByIdAsync(solicitud.EmpleadoSolicitanteId, cancellationToken)
            ?? throw new NotFoundException($"No existe un empleado con el id {solicitud.EmpleadoSolicitanteId}.");

        if (solicitante.EmpresaId != solicitud.EmpresaId)
            throw new BadRequestException($"El empleado {solicitante.EmpleadoId} no pertenece a la empresa {solicitud.EmpresaId}.");

        // Regla: el empleado debe haber subido su licencia antes de usar la app
        if (!solicitante.TieneLicencia)
            throw new BadRequestException("El empleado debe subir su licencia de conducir antes de solicitar un carro.");

        // Con el id de la pendiente la app puede quedarse con ella (por ejemplo, una versión sin UUID que reintenta)
        if (await _solicitudes.GetIdPendienteAsync(solicitud.EmpleadoSolicitanteId, solicitud.CarroId, cancellationToken) is { } pendienteId)
        {
            throw new ConflictException(
                "El empleado ya tiene una solicitud pendiente para este carro.",
                CodigosConflicto.SolicitudPendiente,
                new Dictionary<string, object?> { ["solicitudReservaId"] = pendienteId });
        }

        // Unit of Work con transacción: primero se guarda la solicitud (para tener su id)
        // y luego las notificaciones que la referencian; si algo falla, no queda nada a medias.
        await _unidad.EjecutarEnTransaccionAsync(async _ =>
        {
            await _solicitudes.AddAsync(solicitud, cancellationToken);
            await _unidad.SaveChangesAsync(cancellationToken);

            var confirmadores = await _empleados.GetIdsConPrivilegioAsync(solicitud.EmpresaId, Permisos.SolicitudAprobar, cancellationToken);

            var notificaciones = confirmadores
                .Where(id => id != solicitud.EmpleadoSolicitanteId)
                .Select(id => Notificacion.Crear(
                    solicitud.EmpresaId,
                    id,
                    TipoNotificacion.NuevaSolicitud,
                    solicitud.SolicitudReservaId,
                    $"{solicitante.NombreCompleto} solicitó el carro {carro.Marca} {carro.Modelo} ({carro.Placas})."));

            await _notificador.AgregarAsync(notificaciones, cancellationToken);
        }, cancellationToken);

        // SolicitudReservaId y FechaSolicitud ya vienen asignados por la base de datos
        return await _mapper.Map<SolicitudReservaDto>(solicitud).ConDatosAsync(_empleados, _carros, _storage, cancellationToken);
    }
}
