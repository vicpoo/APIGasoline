using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Fechas;
using APIGasoline.Application.Features.CentrosCosto.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Features.Viajes.Common;

/// <summary>
/// Validaciones contra otras entidades al registrar un viaje. Devuelven el carro (rastreado) para poder
/// actualizar su kilometraje.
/// - <see cref="ValidarInicioEnLineaAsync"/>: "Iniciar viaje" (POST /api/viajes).
/// - <see cref="ValidarSincronizacionAsync"/>: viaje hecho sin red que llega completo (POST /api/viajes/sincronizar).
/// La única diferencia: en línea y sin reserva, el carro debe estar disponible ahora. La reserva se valida
/// igual en los dos por la fecha de inicio del viaje (H-07), porque un "iniciar" también puede llegar tarde
/// desde la cola del teléfono.
/// H-12: es un servicio (scoped) con los repositorios que usa, no un helper que recibe todo el IUnitOfWork.
/// </summary>
internal sealed class ViajeValidator
{
    private readonly IEmpresaRepository _empresas;
    private readonly ICarroRepository _carros;
    private readonly IEmpleadoRepository _empleados;
    private readonly ISolicitudReservaRepository _solicitudes;
    private readonly IViajeRepository _viajes;
    private readonly ICentroCostoRepository _centrosCosto;

    public ViajeValidator(
        IEmpresaRepository empresas,
        ICarroRepository carros,
        IEmpleadoRepository empleados,
        ISolicitudReservaRepository solicitudes,
        IViajeRepository viajes,
        ICentroCostoRepository centrosCosto)
    {
        _empresas = empresas;
        _carros = carros;
        _empleados = empleados;
        _solicitudes = solicitudes;
        _viajes = viajes;
        _centrosCosto = centrosCosto;
    }

    public async Task<Carro> ValidarInicioEnLineaAsync(Viaje viaje, CancellationToken cancellationToken)
    {
        var (carro, solicitud) = await ValidarComunAsync(viaje, cancellationToken);

        // Sin reserva, el carro debe estar libre
        if (solicitud is null && !carro.EstaDisponible)
        {
            throw new ConflictException(
                $"El carro {carro.CarroId} no está disponible (estado actual: {carro.Estado}).",
                CodigosConflicto.CarroNoDisponible,
                new Dictionary<string, object?> { ["estado"] = carro.Estado });
        }

        await ValidarSinOtroViajeEnCursoAsync(viaje, carro, cancellationToken);
        return carro;
    }

    public async Task<Carro> ValidarSincronizacionAsync(Viaje viaje, CancellationToken cancellationToken)
    {
        var (carro, _) = await ValidarComunAsync(viaje, cancellationToken);

        await ValidarSinOtroViajeEnCursoAsync(viaje, carro, cancellationToken);
        return carro;
    }

    private async Task<(Carro Carro, SolicitudReserva? Solicitud)> ValidarComunAsync(Viaje viaje, CancellationToken cancellationToken)
    {
        if (!await _empresas.ExistsAsync(viaje.EmpresaId, cancellationToken))
            throw new NotFoundException($"No existe una empresa con el id {viaje.EmpresaId}.");

        var carro = await _carros.GetByIdAsync(viaje.CarroId, cancellationToken)
            ?? throw new NotFoundException($"No existe un carro con el id {viaje.CarroId}.");

        if (carro.EmpresaId != viaje.EmpresaId)
            throw new BadRequestException($"El carro {carro.CarroId} no pertenece a la empresa {viaje.EmpresaId}.");

        var operador = await _empleados.GetByIdAsync(viaje.EmpleadoOperadorId, cancellationToken)
            ?? throw new NotFoundException($"No existe un empleado con el id {viaje.EmpleadoOperadorId}.");

        if (operador.EmpresaId != viaje.EmpresaId)
            throw new BadRequestException($"El empleado {operador.EmpleadoId} no pertenece a la empresa {viaje.EmpresaId}.");

        SolicitudReserva? solicitud = null;

        if (viaje.SolicitudReservaId is not null)
        {
            solicitud = await _solicitudes.GetByIdAsync(viaje.SolicitudReservaId.Value, cancellationToken)
                ?? throw new NotFoundException($"No existe una solicitud de reserva con el id {viaje.SolicitudReservaId}.");

            if (solicitud.CarroId != viaje.CarroId || solicitud.EmpresaId != viaje.EmpresaId)
                throw new BadRequestException("La solicitud de reserva no corresponde al carro y empresa del viaje.");

            if (solicitud.EmpleadoSolicitanteId != viaje.EmpleadoOperadorId)
                throw new BadRequestException("El operador del viaje debe ser el empleado que tiene la reserva.");

            // H-07: aprobada, o liberada / cancelada DESPUÉS de que empezó el viaje (el operador manejaba
            // sin red mientras un administrador le quitaba el carro: el viaje es real y no se pierde)
            if (!solicitud.PermitiaIniciarViajeEn(viaje.FechaInicio))
            {
                throw new ConflictException(
                    $"La solicitud de reserva no permitía usar el carro al iniciar el viaje (estado actual: {solicitud.Estado}).",
                    CodigosConflicto.ReservaNoVigente,
                    new Dictionary<string, object?>
                    {
                        ["solicitudReservaId"] = solicitud.SolicitudReservaId,
                        ["estado"] = solicitud.Estado
                    });
            }
        }

        await CentroCostoValidator.ValidarAsync(_centrosCosto, viaje.EmpresaId, viaje.CentroCostoId, cancellationToken);

        return (carro, solicitud);
    }

    private async Task ValidarSinOtroViajeEnCursoAsync(Viaje viaje, Carro carro, CancellationToken cancellationToken)
    {
        if (viaje.EstaEnCurso && await _viajes.GetEnCursoPorCarroAsync(viaje.CarroId, cancellationToken) is { } enCurso)
        {
            // Con el UUID del cliente un reintento ya no llega aquí (se reconoce antes), así que este
            // sí es OTRO viaje. Se mandan sus datos para que la app (o un supervisor) sepa cuál cerrar.
            throw OtroViajeEnCurso(carro, enCurso);
        }
    }

    /// <summary>
    /// Se llama cuando el guardado de un viaje nuevo chocó con otra petición simultánea (el índice único
    /// lo rechazó o SQL Server la eligió en un interbloqueo). Los cambios pendientes ya se descartaron.
    /// - Si ya existe un viaje con ese mismo id, el otro guardado era el mismo viaje (dos reintentos al
    ///   mismo tiempo): se regresa para responder como reintento.
    /// - Si el carro ya tiene otro viaje en curso, 409 VIAJE_EN_CURSO con los datos de ese viaje (H-20:
    ///   antes salía el 409 genérico del índice, sin código ni id).
    /// - Cualquier otro choque es temporal: 503 para que la app repita la petición.
    /// </summary>
    public async Task<Viaje> ResolverChoqueAlRegistrarAsync(Viaje nuevo, Carro carro, CancellationToken cancellationToken)
    {
        if (await _viajes.GetByIdAsync(nuevo.ViajeId, cancellationToken) is { } mismo)
        {
            ReintentoRegistro.ValidarViaje(mismo, nuevo.EmpresaId, nuevo.CarroId, nuevo.EmpleadoOperadorId);
            return mismo;
        }

        if (nuevo.EstaEnCurso && await _viajes.GetEnCursoPorCarroAsync(nuevo.CarroId, cancellationToken) is { } enCurso)
            throw OtroViajeEnCurso(carro, enCurso);

        throw new ReintentarMasTardeException("El viaje chocó con otro registro guardado al mismo tiempo. Vuelve a intentarlo en unos segundos.");
    }

    private static ConflictException OtroViajeEnCurso(Carro carro, Viaje enCurso)
        => new(
            $"El carro {carro.Placas} ya tiene otro viaje en curso (iniciado el {ZonaNegocio.DeUtcALocal(enCurso.FechaInicio):dd/MM/yyyy HH:mm}). Pide a tu supervisor que lo cierre.",
            CodigosConflicto.ViajeEnCurso,
            new Dictionary<string, object?>
            {
                ["viajeId"] = enCurso.ViajeId,
                ["empleadoOperadorId"] = enCurso.EmpleadoOperadorId,
                ["fechaInicio"] = enCurso.FechaInicio
            });
}
