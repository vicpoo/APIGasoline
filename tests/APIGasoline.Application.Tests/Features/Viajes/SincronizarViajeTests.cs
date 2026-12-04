using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Features.RutasProcesadas.Notifications;
using APIGasoline.Application.Features.Viajes.Commands;
using APIGasoline.Application.Features.Viajes.DTOs;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Application.Tests.Features.Auth;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Application.Tests.Features.Viajes;

/// <summary>
/// H-12: subida de un viaje hecho sin red (POST /api/viajes/sincronizar). Puede llegar en curso, finalizado
/// o interrumpido, con sus pausas; un reintento devuelve lo que ya está en el servidor.
/// </summary>
public class SincronizarViajeTests
{
    private static readonly DateTime Inicio = new(2026, 11, 28, 8, 0, 0);
    private static readonly DateTime Fin = Inicio.AddHours(4);

    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly Empresa _empresa = Empresa.Crear("Empresa de prueba");
    private readonly Empleado _operador;
    private readonly Carro _carro;

    public SincronizarViajeTests()
    {
        _operador = Empleado.Crear(_empresa.EmpresaId, Id(20), "Operador de prueba");
        _carro = Carro.Crear(_empresa.EmpresaId, "Nissan", "NP300", 2023, "Blanco", "DFG-123-A", null, 80m, 15000m, 2026);

        _uow.Empresas.Empresas.Add(_empresa);
        _uow.Empleados.Empleados.Add(_operador);
        _uow.Carros.Carros.Add(_carro);
    }

    [Fact]
    public async Task Un_viaje_finalizado_se_guarda_avanza_el_odometro_y_procesa_su_ruta()
    {
        var dto = await Sincronizar(Comando(EstadoViaje.Finalizado, Fin, 15140m, viajeId: Id(10)));

        Assert.Equal(EstadoViaje.Finalizado, dto.Estado);
        Assert.Single(_uow.Viajes.Viajes);
        Assert.Equal(15140m, _carro.KilometrajeActual);
        Assert.Equal(Id(10), Assert.IsType<RutaViajeModificadaNotification>(Assert.Single(_publicador.Publicadas)).ViajeId);
    }

    [Fact]
    public async Task Un_viaje_en_curso_se_guarda_sin_procesar_la_ruta_todavia()
    {
        var dto = await Sincronizar(Comando(EstadoViaje.EnCurso, null, null));

        Assert.Equal(EstadoViaje.EnCurso, dto.Estado);
        Assert.Equal(15000m, _carro.KilometrajeActual);
        Assert.Empty(_publicador.Publicadas);
    }

    [Fact]
    public async Task El_reintento_devuelve_el_viaje_del_servidor_sin_crearlo_otra_vez()
    {
        await Sincronizar(Comando(EstadoViaje.Finalizado, Fin, 15140m, viajeId: Id(10)));
        var guardados = _uow.Guardados;

        var reintento = await Sincronizar(Comando(EstadoViaje.Finalizado, Fin, 15140m, viajeId: Id(10)));

        Assert.Equal(Id(10), reintento.ViajeId);
        Assert.Single(_uow.Viajes.Viajes);
        Assert.Equal(guardados, _uow.Guardados);
        Assert.Single(_publicador.Publicadas);
    }

    [Fact]
    public async Task Un_viaje_viejo_con_menos_kilometraje_no_regresa_el_odometro()
    {
        _carro.AvanzarKilometraje(15300m); // otro viaje posterior ya se sincronizó

        await Sincronizar(Comando(EstadoViaje.Finalizado, Fin, 15140m));

        Assert.Equal(15300m, _carro.KilometrajeActual);
    }

    [Fact]
    public async Task Finalizado_sin_kilometraje_final_es_400()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Sincronizar(Comando(EstadoViaje.Finalizado, Fin, null)));

        Assert.Empty(_uow.Viajes.Viajes);
    }

    [Fact]
    public async Task Interrumpido_conserva_el_motivo()
    {
        var dto = await Sincronizar(Comando(EstadoViaje.Interrumpido, Fin, 15050m, motivo: "Ponchadura"));

        Assert.Equal(EstadoViaje.Interrumpido, dto.Estado);
        Assert.Equal("Ponchadura", Assert.Single(_uow.Viajes.Viajes).MotivoInterrupcion);
        Assert.Equal(15050m, _carro.KilometrajeActual);
    }

    [Fact]
    public async Task Las_pausas_hechas_sin_red_se_guardan_con_el_viaje()
    {
        var pausas = new List<DatosPausa> { new(Inicio.AddHours(1), Inicio.AddHours(1.5), "Comida", null, null) };

        await Sincronizar(Comando(EstadoViaje.Finalizado, Fin, 15140m) with { Pausas = pausas });

        var pausa = Assert.Single(_uow.ViajePausas.Pausas);
        Assert.Equal(Assert.Single(_uow.Viajes.Viajes).ViajeId, pausa.ViajeId);
    }

    [Fact]
    public async Task En_curso_con_otro_viaje_abierto_en_el_carro_es_409_VIAJE_EN_CURSO()
    {
        _uow.Viajes.Viajes.Add(Viaje.Iniciar(_empresa.EmpresaId, _carro.CarroId, null, Id(77), Inicio.AddDays(-1), null, null, 14900m));

        var ex = await Assert.ThrowsAsync<ConflictException>(() => Sincronizar(Comando(EstadoViaje.EnCurso, null, null)));

        Assert.Equal(CodigosConflicto.ViajeEnCurso, ex.Codigo);
    }

    [Fact]
    public async Task Un_carro_de_otra_empresa_es_400()
    {
        var ajeno = Carro.Crear(Id(999), "Ford", "Ranger", 2022, "Gris", "ZZZ-000-Z", null, 80m, 1000m, 2026);
        _uow.Carros.Carros.Add(ajeno);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            Sincronizar(Comando(EstadoViaje.Finalizado, Fin, 1100m) with { CarroId = ajeno.CarroId, KilometrajeInicial = 1000m }));
    }

    private SincronizarViajeCommand Comando(EstadoViaje estado, DateTime? fin, decimal? kilometrajeFinal, string? motivo = null, Guid? viajeId = null)
        => new(_empresa.EmpresaId, _carro.CarroId, null, _operador.EmpleadoId, Inicio, null, null, 15000m,
            estado, fin, null, null, kilometrajeFinal, motivo, ViajeId: viajeId);

    private Task<ViajeDto> Sincronizar(SincronizarViajeCommand comando)
    {
        var usuario = new UsuarioActualFalso(_operador.UsuarioId, null) { EmpleadoId = _operador.EmpleadoId, EmpresaId = _empresa.EmpresaId };
        var handler = new SincronizarViajeCommandHandler(
            _uow, _uow.ViajePausas, _uow.Viajes, ServiciosConRepositorios.ViajeValidator(_uow),
            MapeadorReal.Crear(), new AlmacenamientoEnMemoria(), _publicador, new RelojFijo(Fin.AddDays(1)), usuario);

        return handler.Handle(comando, CancellationToken.None);
    }
}
