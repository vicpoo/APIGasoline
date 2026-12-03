using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Features.Viajes.Common;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Application.Tests.Features.Viajes;

/// <summary>
/// H-07: un viaje hecho sin red se acepta aunque un administrador haya liberado o cancelado la reserva
/// mientras tanto, siempre que el viaje haya EMPEZADO antes. Si empezó después, 409 RESERVA_NO_VIGENTE.
/// </summary>
public class ReservaVigenteAlRegistrarViajeTests
{
    private static readonly DateTime Aprobacion = new(2026, 11, 20, 7, 0, 0);
    private static readonly DateTime InicioViaje = Aprobacion.AddHours(1);

    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly Empresa _empresa = Empresa.Crear("Empresa de prueba");
    private readonly Carro _carro;
    private readonly Empleado _operador;
    private readonly SolicitudReserva _reserva;

    public ReservaVigenteAlRegistrarViajeTests()
    {
        _carro = Carro.Crear(_empresa.EmpresaId, "Nissan", "NP300", 2023, "Blanco", "DFG-123-A", null, 80m, 15000m, 2026, EstadoCarro.Ocupado);
        _operador = Empleado.Crear(_empresa.EmpresaId, Id(20), "Operador de prueba");
        _reserva = SolicitudReserva.Crear(_empresa.EmpresaId, _carro.CarroId, _operador.EmpleadoId, "Visita a cliente");
        _reserva.Aprobar(Id(5), Aprobacion);

        _uow.Empresas.Empresas.Add(_empresa);
        _uow.Carros.Carros.Add(_carro);
        _uow.Empleados.Empleados.Add(_operador);
        _uow.SolicitudesReserva.Solicitudes.Add(_reserva);
    }

    [Fact]
    public async Task Un_viaje_sincronizado_que_empezo_antes_de_que_desvincularan_el_carro_se_acepta()
    {
        _reserva.Finalizar(InicioViaje.AddHours(1)); // el administrador desvinculó el carro con el viaje en camino

        var carro = await ServiciosConRepositorios.ViajeValidator(_uow).ValidarSincronizacionAsync(ViajeCerrado(InicioViaje), CancellationToken.None);

        Assert.Same(_carro, carro);
    }

    [Fact]
    public async Task Un_iniciar_que_llega_tarde_desde_la_cola_del_telefono_tambien_se_acepta()
    {
        _reserva.Finalizar(InicioViaje.AddHours(1));

        await ServiciosConRepositorios.ViajeValidator(_uow).ValidarInicioEnLineaAsync(ViajeEnCurso(InicioViaje), CancellationToken.None);
    }

    [Fact]
    public async Task Un_viaje_que_empezo_despues_de_liberar_la_reserva_es_409_RESERVA_NO_VIGENTE()
    {
        _reserva.Finalizar(InicioViaje.AddHours(-0.5));

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            ServiciosConRepositorios.ViajeValidator(_uow).ValidarSincronizacionAsync(ViajeCerrado(InicioViaje), CancellationToken.None));

        Assert.Equal(CodigosConflicto.ReservaNoVigente, ex.Codigo);
        Assert.Equal(_reserva.SolicitudReservaId, ex.Datos!["solicitudReservaId"]);
        Assert.Equal(EstadoSolicitudReserva.Finalizada, ex.Datos["estado"]);
    }

    [Fact]
    public async Task Una_reserva_cancelada_despues_del_inicio_se_acepta_al_sincronizar()
    {
        _reserva.Cancelar(InicioViaje.AddMinutes(30));

        await ServiciosConRepositorios.ViajeValidator(_uow).ValidarSincronizacionAsync(ViajeCerrado(InicioViaje), CancellationToken.None);
    }

    [Fact]
    public async Task Sin_reserva_y_con_el_carro_ocupado_iniciar_en_linea_es_409_CARRO_NO_DISPONIBLE()
    {
        var viaje = Viaje.Iniciar(_empresa.EmpresaId, _carro.CarroId, null, _operador.EmpleadoId, InicioViaje, null, null, 15000m);

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            ServiciosConRepositorios.ViajeValidator(_uow).ValidarInicioEnLineaAsync(viaje, CancellationToken.None));

        Assert.Equal(CodigosConflicto.CarroNoDisponible, ex.Codigo);
    }

    private Viaje ViajeEnCurso(DateTime inicio)
        => Viaje.Iniciar(_empresa.EmpresaId, _carro.CarroId, _reserva.SolicitudReservaId, _operador.EmpleadoId, inicio, null, null, 15000m, viajeId: Id(30));

    private Viaje ViajeCerrado(DateTime inicio)
    {
        var viaje = ViajeEnCurso(inicio);
        viaje.Finalizar(inicio.AddHours(2), null, null, 15100m);
        return viaje;
    }
}
