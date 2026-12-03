using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Models;
using APIGasoline.Application.Common.Security;
using APIGasoline.Application.Features.CargasCombustible.Commands;
using APIGasoline.Application.Features.CargasCombustible.DTOs;
using APIGasoline.Application.Features.CargasCombustible.Notifications;
using APIGasoline.Application.Features.RutasProcesadas.Notifications;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Application.Tests.Features.Auth;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Application.Tests.Features.CargasCombustible;

/// <summary>
/// H-12: alta, corrección y borrado de cargas sin base de datos. Lo importante: el comprobante solo se
/// sube si los datos son válidos, se quita si el guardado falla, los reintentos no duplican y las
/// correcciones dejan su motivo para la auditoría.
/// </summary>
public class CargasCombustibleHandlersTests
{
    private static readonly DateTime Inicio = new(2026, 11, 30, 8, 0, 0);
    private static readonly DateTime Ahora = Inicio.AddHours(3);

    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly AlmacenamientoEnMemoria _storage = new();
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly AuditoriaEnMemoria _auditoria = new();
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly Empresa _empresa = Empresa.Crear("Empresa de prueba");
    private readonly Empleado _operador;
    private readonly Carro _carro;
    private readonly Viaje _viaje;

    public CargasCombustibleHandlersTests()
    {
        _operador = Empleado.Crear(_empresa.EmpresaId, Id(20), "Operador de prueba");
        _carro = Carro.Crear(_empresa.EmpresaId, "Nissan", "NP300", 2023, "Blanco", "DFG-123-A", null, 80m, 15000m, 2026);
        _viaje = Viaje.Iniciar(_empresa.EmpresaId, _carro.CarroId, null, _operador.EmpleadoId, Inicio, null, null, 15000m);

        _uow.Empresas.Empresas.Add(_empresa);
        _uow.Empleados.Empleados.Add(_operador);
        _uow.Carros.Carros.Add(_carro);
        _uow.Viajes.Viajes.Add(_viaje);
    }

    // --- Alta ---

    [Fact]
    public async Task Registrar_sube_el_comprobante_y_guarda_la_carga_en_una_transaccion()
    {
        var dto = await Crear(litros: 40m, lat: 16.75m, lng: -93.11m);

        var carga = Assert.Single(_uow.CargasCombustible.Cargas);
        Assert.Equal(dto.CargaCombustibleId, carga.CargaCombustibleId);
        Assert.Contains(carga.FotoComprobante, _storage.Llaves);
        Assert.Equal(1, _uow.Confirmadas);
        Assert.Empty(_publicador.Publicadas);
    }

    [Fact]
    public async Task Sin_ubicacion_en_un_viaje_en_curso_se_pide_ubicarla_con_la_ruta()
    {
        await Crear(litros: 40m);

        Assert.IsType<UbicacionCargasPendienteNotification>(Assert.Single(_publicador.Publicadas));
    }

    [Fact]
    public async Task En_un_viaje_cerrado_se_recalcula_el_rendimiento()
    {
        _viaje.Finalizar(Inicio.AddHours(2), null, null, 15120m);

        await Crear(litros: 40m, fecha: Inicio.AddHours(1));

        Assert.IsType<RutaViajeModificadaNotification>(Assert.Single(_publicador.Publicadas));
    }

    [Fact]
    public async Task El_reintento_con_el_mismo_id_devuelve_la_carga_sin_subir_ni_guardar_otra_vez()
    {
        var id = Id(500);
        await Crear(litros: 40m, id: id);
        var guardados = _uow.Guardados;

        var reintento = await Crear(litros: 40m, id: id);

        Assert.Equal(id, reintento.CargaCombustibleId);
        Assert.Single(_uow.CargasCombustible.Cargas);
        Assert.Single(_storage.Llaves);
        Assert.Equal(guardados, _uow.Guardados);
    }

    [Fact]
    public async Task Litros_por_encima_del_tanque_se_rechazan_sin_subir_el_archivo()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Crear(litros: 95m));

        Assert.Empty(_storage.Llaves);
        Assert.Empty(_uow.CargasCombustible.Cargas);
    }

    [Fact]
    public async Task Si_el_guardado_falla_se_borra_el_comprobante_que_ya_se_habia_subido()
    {
        _uow.FallarAlGuardar = new InvalidOperationException("La base de datos no respondió.");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Crear(litros: 40m));

        Assert.Empty(_storage.Llaves);
        Assert.Equal(1, _uow.Deshechas);
    }

    // --- Corrección ---

    [Fact]
    public async Task Corregir_sin_motivo_es_400()
    {
        var carga = AgregarCarga();

        await Assert.ThrowsAsync<BadRequestException>(() => Corregir(carga, 35m, motivo: "  "));
    }

    [Fact]
    public async Task El_operador_corrige_su_viaje_en_curso_y_queda_el_motivo_para_la_auditoria()
    {
        var carga = AgregarCarga();

        await Corregir(carga, 35m, motivo: "Escribí mal los litros");

        Assert.Equal(35m, carga.Litros);
        Assert.True(carga.Corregido);
        Assert.Equal(AccionAuditoria.Corregir, _auditoria.ObtenerAccion(carga.CargaCombustibleId));
        Assert.Equal("Escribí mal los litros", _auditoria.ObtenerMotivo(carga.CargaCombustibleId));
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task Corregir_una_carga_de_un_viaje_cerrado_sin_privilegio_es_403()
    {
        var carga = AgregarCarga();
        _viaje.Finalizar(Inicio.AddHours(2), null, null, 15120m);

        await Assert.ThrowsAsync<ForbiddenException>(() => Corregir(carga, 35m, motivo: "Ajuste"));

        Assert.Equal(40m, carga.Litros);
    }

    [Fact]
    public async Task Un_supervisor_con_privilegio_corrige_un_viaje_cerrado_y_se_recalcula_el_rendimiento()
    {
        var carga = AgregarCarga();
        _viaje.Finalizar(Inicio.AddHours(2), null, null, 15120m);
        var supervisor = new UsuarioActualFalso(Id(30), null, Permisos.ViajeCorregirCerrado) { EmpleadoId = Id(31), EmpresaId = _empresa.EmpresaId };

        await Corregir(carga, 35m, motivo: "Ticket revisado", usuario: supervisor);

        Assert.Equal(35m, carga.Litros);
        Assert.IsType<RutaViajeModificadaNotification>(Assert.Single(_publicador.Publicadas));
    }

    [Fact]
    public async Task Con_comprobante_nuevo_se_sube_a_otra_llave_y_el_anterior_se_conserva_como_evidencia()
    {
        var carga = AgregarCarga();
        var anterior = carga.FotoComprobante;

        await Corregir(carga, 40m, motivo: "Foto ilegible", foto: ArchivosPrueba.Jpeg());

        Assert.NotEqual(anterior, carga.FotoComprobante);
        Assert.Contains(carga.FotoComprobante, _storage.Llaves);
        Assert.Equal(1, _uow.Confirmadas);
    }

    // --- Borrado ---

    [Fact]
    public async Task Eliminar_quita_la_carga_registra_el_motivo_y_avisa_para_recalcular()
    {
        var carga = AgregarCarga();
        var handler = new DeleteCargaCombustibleCommandHandler(_uow, _publicador, Operador(), _auditoria);

        await handler.Handle(new DeleteCargaCombustibleCommand(carga.CargaCombustibleId, "Carga duplicada"), CancellationToken.None);

        Assert.Empty(_uow.CargasCombustible.Cargas);
        Assert.Equal(AccionAuditoria.Eliminar, _auditoria.ObtenerAccion(carga.CargaCombustibleId));
        Assert.IsType<RutaViajeModificadaNotification>(Assert.Single(_publicador.Publicadas));
    }

    private CargaCombustible AgregarCarga()
    {
        var id = Id(600);
        var carga = CargaCombustible.Crear(_empresa.EmpresaId, _viaje.ViajeId, 40m, 900m,
            $"empresas/{_empresa.EmpresaId}/viajes/{_viaje.ViajeId}/cargas/{id}/comprobante.jpg",
            Inicio.AddHours(1), 16.75m, -93.11m, id);
        _uow.CargasCombustible.Cargas.Add(carga);
        return carga;
    }

    private UsuarioActualFalso Operador()
        => new(_operador.UsuarioId, null) { EmpleadoId = _operador.EmpleadoId, EmpresaId = _empresa.EmpresaId };

    private Task<CargaCombustibleDto> Crear(decimal litros, decimal? lat = null, decimal? lng = null, DateTime? fecha = null, Guid? id = null)
    {
        var handler = new CreateCargaCombustibleCommandHandler(_uow, _uow.CargasCombustible, _uow.Carros, _uow.CentrosCosto!, _uow.Viajes, MapeadorReal.Crear(), _reloj, _storage, _publicador, Operador());
        var comando = new CreateCargaCombustibleCommand(
            _viaje.ViajeId, litros, 900m, ArchivosPrueba.Jpeg(), fecha ?? Inicio.AddHours(1), lat, lng, CargaCombustibleId: id);

        return handler.Handle(comando, CancellationToken.None);
    }

    private Task<CargaCombustibleDto> Corregir(CargaCombustible carga, decimal litros, string? motivo, ArchivoEntrada? foto = null, UsuarioActualFalso? usuario = null)
    {
        var handler = new UpdateCargaCombustibleCommandHandler(
            _uow, _uow.CargasCombustible, _uow.Carros, _uow.CentrosCosto!, _uow.Viajes, MapeadorReal.Crear(), _reloj, _storage, _publicador, usuario ?? Operador(), _auditoria);
        var comando = new UpdateCargaCombustibleCommand(
            carga.CargaCombustibleId, litros, carga.Monto, foto, carga.FechaCarga, carga.UbicacionLat, carga.UbicacionLng, motivo);

        return handler.Handle(comando, CancellationToken.None);
    }
}
