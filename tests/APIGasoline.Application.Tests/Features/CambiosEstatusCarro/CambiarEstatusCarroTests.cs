using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Outbox;
using APIGasoline.Application.Common.Security;
using APIGasoline.Application.Features.CambiosEstatusCarro.Commands;
using APIGasoline.Application.Features.CambiosEstatusCarro.DTOs;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Application.Tests.Features.Auth;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Application.Tests.Features.CambiosEstatusCarro;

/// <summary>
/// H-12: el handler de cambio de estatus (antes solo se probaba por HTTP con Docker). Cubre las reglas
/// contra otras entidades, la interrupción del viaje afectado, los avisos y que todo se guarde en una
/// sola transacción.
/// </summary>
public class CambiarEstatusCarroTests
{
    private static readonly DateTime Ahora = new(2026, 11, 30, 12, 0, 0);
    private static readonly DateTime InicioViaje = Ahora.AddHours(-2);

    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly Empresa _empresa = Empresa.Crear("Empresa de prueba");
    private readonly Empleado _supervisor;
    private readonly Empleado _operador;
    private readonly Empleado _confirmador;

    public CambiarEstatusCarroTests()
    {
        _supervisor = Empleado.Crear(_empresa.EmpresaId, Id(30), "Supervisor de prueba");
        _operador = Empleado.Crear(_empresa.EmpresaId, Id(20), "Operador de prueba");
        _confirmador = Empleado.Crear(_empresa.EmpresaId, Id(40), "Confirmador de prueba");

        _uow.Empresas.Empresas.Add(_empresa);
        _uow.Empleados.Empleados.AddRange([_supervisor, _operador, _confirmador]);
        _uow.Empleados.ConPrivilegio[Permisos.SolicitudAprobar] = [_supervisor.EmpleadoId, _confirmador.EmpleadoId];
    }

    [Fact]
    public async Task Mandar_a_mantenimiento_un_carro_libre_guarda_el_cambio_en_una_transaccion()
    {
        var carro = AgregarCarro(EstadoCarro.Disponible);

        var dto = await Ejecutar(_supervisor, Comando(carro, EstadoCarro.EnMantenimiento, "Afinación"));

        Assert.Equal(EstadoCarro.EnMantenimiento, carro.Estado);
        Assert.Equal(EstadoCarro.Disponible, dto.EstatusAnterior);
        Assert.Single(_uow.CambiosEstatusCarro.Cambios);
        Assert.Equal(1, _uow.Confirmadas);
        Assert.Empty(_uow.Notificaciones.Notificaciones);
    }

    [Fact]
    public async Task El_estatus_ocupado_no_se_asigna_a_mano()
    {
        var carro = AgregarCarro(EstadoCarro.Disponible);

        await Assert.ThrowsAsync<BadRequestException>(() => Ejecutar(_supervisor, Comando(carro, EstadoCarro.Ocupado)));

        Assert.Empty(_uow.CambiosEstatusCarro.Cambios);
    }

    [Fact]
    public async Task Un_carro_asignado_no_se_libera_desde_aqui()
    {
        var carro = AgregarCarro(EstadoCarro.Ocupado);
        AgregarReservaAprobada(carro, _operador);

        await Assert.ThrowsAsync<ConflictException>(() => Ejecutar(_supervisor, Comando(carro, EstadoCarro.Disponible)));

        Assert.Equal(EstadoCarro.Ocupado, carro.Estado);
    }

    [Fact]
    public async Task Un_empleado_de_otra_empresa_no_cambia_el_estatus()
    {
        var carro = AgregarCarro(EstadoCarro.Disponible);
        var ajeno = Empleado.Crear(Id(999), Id(50), "Empleado de otra empresa");
        _uow.Empleados.Empleados.Add(ajeno);

        await Assert.ThrowsAsync<BadRequestException>(() => Ejecutar(ajeno, Comando(carro, EstadoCarro.EnMantenimiento, "Falla")));
    }

    [Fact]
    public async Task A_mantenimiento_con_viaje_en_curso_sin_indicarlo_es_409_y_no_cambia_nada()
    {
        var carro = AgregarCarro(EstadoCarro.Disponible);
        AgregarViajeEnCurso(carro);

        await Assert.ThrowsAsync<ConflictException>(() => Ejecutar(_supervisor, Comando(carro, EstadoCarro.EnMantenimiento, "Falla")));

        Assert.Equal(EstadoCarro.Disponible, carro.Estado);
        Assert.Empty(_uow.CambiosEstatusCarro.Cambios);
        Assert.Equal(0, _uow.Guardados);
    }

    [Fact]
    public async Task Con_el_viaje_afectado_indicado_el_viaje_se_interrumpe_con_el_motivo_del_cambio()
    {
        var carro = AgregarCarro(EstadoCarro.Disponible);
        var viaje = AgregarViajeEnCurso(carro);

        await Ejecutar(_supervisor, Comando(carro, EstadoCarro.EnMantenimiento, "Se calentó el motor", viaje.ViajeId, Ahora));

        Assert.Equal(EstadoViaje.Interrumpido, viaje.Estado);
        Assert.Equal("Se calentó el motor", viaje.MotivoInterrupcion);
        Assert.Equal(Ahora, viaje.FechaFin);
    }

    [Fact]
    public async Task El_viaje_afectado_debe_ser_del_mismo_carro()
    {
        var carro = AgregarCarro(EstadoCarro.Disponible);
        var otroCarro = AgregarCarro(EstadoCarro.Disponible, "XYZ-987-B");
        var viajeDeOtro = AgregarViajeEnCurso(otroCarro);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            Ejecutar(_supervisor, Comando(carro, EstadoCarro.EnMantenimiento, "Falla", viajeDeOtro.ViajeId)));

        Assert.True(viajeDeOtro.EstaEnCurso);
    }

    [Fact]
    public async Task Si_otra_persona_cambia_el_carro_asignado_se_avisa_a_quien_lo_tiene()
    {
        var carro = AgregarCarro(EstadoCarro.Ocupado);
        AgregarReservaAprobada(carro, _operador);

        var dto = await Ejecutar(_supervisor, Comando(carro, EstadoCarro.EnMantenimiento, "Revisión programada"));

        var aviso = Assert.Single(_uow.Notificaciones.Notificaciones);
        Assert.Equal(_operador.EmpleadoId, aviso.EmpleadoDestinatarioId);
        Assert.Equal(TipoNotificacion.CambioEstatusForzado, aviso.Tipo);
        Assert.Equal(dto.CambioEstatusCarroId, aviso.ReferenciaId);
        // El push sale por el outbox, en la misma transacción que la notificación
        Assert.Single(_uow.OutboxMensajes.Mensajes);
    }

    [Fact]
    public async Task Si_quien_tiene_el_carro_reporta_una_falla_se_avisa_a_los_confirmadores_menos_a_el()
    {
        _uow.Empleados.ConPrivilegio[Permisos.SolicitudAprobar].Add(_operador.EmpleadoId);
        var carro = AgregarCarro(EstadoCarro.Ocupado);
        AgregarReservaAprobada(carro, _operador);

        await Ejecutar(_operador, Comando(carro, EstadoCarro.EnMantenimiento, "Ruido en los frenos"));

        var destinatarios = _uow.Notificaciones.Notificaciones.Select(n => n.EmpleadoDestinatarioId).ToHashSet();
        Assert.Equal(2, destinatarios.Count);
        Assert.Contains(_supervisor.EmpleadoId, destinatarios);
        Assert.Contains(_confirmador.EmpleadoId, destinatarios);
        Assert.DoesNotContain(_operador.EmpleadoId, destinatarios);
        Assert.All(_uow.Notificaciones.Notificaciones, n => Assert.Equal(TipoNotificacion.ReporteMantenimiento, n.Tipo));
    }

    [Fact]
    public async Task Si_falla_el_guardado_la_transaccion_se_deshace()
    {
        var carro = AgregarCarro(EstadoCarro.Disponible);
        _uow.FallarAlGuardar = new InvalidOperationException("La base de datos no respondió.");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Ejecutar(_supervisor, Comando(carro, EstadoCarro.EnMantenimiento, "Afinación")));

        Assert.Equal(1, _uow.Deshechas);
        Assert.Equal(0, _uow.Confirmadas);
    }

    private Carro AgregarCarro(EstadoCarro estado, string placas = "DFG-123-A")
    {
        var carro = Carro.Crear(_empresa.EmpresaId, "Nissan", "NP300", 2023, "Blanco", placas, null, 80m, 15000m, 2026, estado);
        _uow.Carros.Carros.Add(carro);
        return carro;
    }

    private void AgregarReservaAprobada(Carro carro, Empleado empleado)
    {
        var reserva = SolicitudReserva.Crear(_empresa.EmpresaId, carro.CarroId, empleado.EmpleadoId, "Visita a cliente");
        reserva.Aprobar(_supervisor.EmpleadoId, InicioViaje.AddHours(-1));
        _uow.SolicitudesReserva.Solicitudes.Add(reserva);
    }

    private Viaje AgregarViajeEnCurso(Carro carro)
    {
        var viaje = Viaje.Iniciar(_empresa.EmpresaId, carro.CarroId, null, _operador.EmpleadoId, InicioViaje, null, null, 15000m);
        _uow.Viajes.Viajes.Add(viaje);
        return viaje;
    }

    private static CambiarEstatusCarroCommand Comando(
        Carro carro,
        EstadoCarro estatus,
        string? motivo = null,
        Guid? viajeAfectadoId = null,
        DateTime? fechaCambio = null)
        => new(carro.CarroId, estatus, motivo, viajeAfectadoId, fechaCambio, null);

    private Task<CambioEstatusCarroDto> Ejecutar(Empleado actor, CambiarEstatusCarroCommand comando)
    {
        var reloj = new RelojFijo(Ahora);
        var usuario = new UsuarioActualFalso(actor.UsuarioId, null) { EmpleadoId = actor.EmpleadoId, EmpresaId = actor.EmpresaId };
        var handler = new CambiarEstatusCarroCommandHandler(
            _uow, _uow.CambiosEstatusCarro, _uow.Carros, _uow.Empleados, _uow.SolicitudesReserva, _uow.ViajePausas, _uow.Viajes,
            MapeadorReal.Crear(), new AlmacenamientoEnMemoria(), reloj, new NotificadorPush(_uow, reloj), usuario);

        return handler.Handle(comando, CancellationToken.None);
    }
}
