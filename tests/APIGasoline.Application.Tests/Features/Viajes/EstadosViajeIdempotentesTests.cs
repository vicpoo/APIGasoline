using APIGasoline.Application.Features.RutasProcesadas.Notifications;
using APIGasoline.Application.Features.Viajes.Commands;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Application.Tests.Features.Auth;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Exceptions;

namespace APIGasoline.Application.Tests.Features.Viajes;

/// <summary>
/// H-01 y H-05: la app reenvía la MISMA petición cuando la respuesta se pierde. Finalizar, interrumpir,
/// pausar y reanudar responden 200 con el viaje sin volver a aplicar el cambio; si el viaje está en otro
/// estado, 409 con código (antes: 400 genérico, que la app tomaba como rechazo permanente).
/// </summary>
public class EstadosViajeIdempotentesTests
{
    private static readonly DateTime Inicio = new(2026, 11, 20, 8, 0, 0);
    private static readonly DateTime Fin = Inicio.AddHours(3);

    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly RelojFijo _reloj = new(Inicio.AddHours(5));
    private readonly UsuarioActualFalso _operador = new(Id(20), null) { EmpleadoId = Id(3), EmpresaId = Id(1) };
    private readonly Carro _carro;
    private readonly Viaje _viaje;

    public EstadosViajeIdempotentesTests()
    {
        _carro = Carro.Crear(Id(1), "Nissan", "NP300", 2023, "Blanco", "DFG-123-A", null, 80m, 15000m, 2026);
        _viaje = Viaje.Iniciar(Id(1), _carro.CarroId, null, Id(3), Inicio, null, null, 15000m, viajeId: Id(10));
        _uow.Carros.Carros.Add(_carro);
        _uow.Viajes.Viajes.Add(_viaje);
    }

    // --- Finalizar (H-01) ---

    [Fact]
    public async Task Finalizar_dos_veces_con_el_mismo_cierre_responde_igual_sin_aplicarlo_otra_vez()
    {
        var primera = await Finalizar(Fin, 15120m);
        var reintento = await Finalizar(Fin.AddMilliseconds(500), 15120m);

        Assert.Equal(EstadoViaje.Finalizado, reintento.Estado);
        Assert.Equal(primera.FechaFin, reintento.FechaFin);
        Assert.Equal(1, _uow.Guardados);
        Assert.Single(_publicador.Publicadas.OfType<RutaViajeModificadaNotification>());
        Assert.Equal(15120m, _carro.KilometrajeActual);
    }

    [Fact]
    public async Task Finalizar_un_viaje_cerrado_con_otro_kilometraje_es_409_VIAJE_YA_CERRADO()
    {
        await Finalizar(Fin, 15120m);

        var ex = await Assert.ThrowsAsync<ConflictoDominioException>(() => Finalizar(Fin, 15200m));

        Assert.Equal(CodigosDominio.ViajeYaCerrado, ex.Codigo);
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task Finalizar_un_viaje_que_un_supervisor_interrumpio_es_409_VIAJE_YA_CERRADO()
    {
        await Interrumpir("El carro pasó a mantenimiento", Fin, null);

        var ex = await Assert.ThrowsAsync<ConflictoDominioException>(() => Finalizar(Fin, 15120m));

        Assert.Equal(CodigosDominio.ViajeYaCerrado, ex.Codigo);
    }

    // --- Interrumpir (H-01) ---

    [Fact]
    public async Task Interrumpir_dos_veces_igual_responde_igual_sin_aplicarlo_otra_vez()
    {
        await Interrumpir("Ponchadura", Fin, 15050m);
        var reintento = await Interrumpir("Ponchadura", Fin, 15050m);

        Assert.Equal(EstadoViaje.Interrumpido, reintento.Estado);
        Assert.Equal(1, _uow.Guardados);
        Assert.Single(_publicador.Publicadas);
    }

    [Fact]
    public async Task Interrumpir_sin_fecha_reintentado_mas_tarde_se_reconoce_por_motivo_y_kilometraje()
    {
        await Interrumpir("Ponchadura", null, null);
        _reloj.UtcNow = _reloj.UtcNow.AddMinutes(2);

        var reintento = await Interrumpir("Ponchadura", null, null);

        Assert.Equal(EstadoViaje.Interrumpido, reintento.Estado);
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task Interrumpir_un_viaje_finalizado_es_409_VIAJE_YA_CERRADO()
    {
        await Finalizar(Fin, 15120m);

        var ex = await Assert.ThrowsAsync<ConflictoDominioException>(() => Interrumpir("Ponchadura", Fin, null));

        Assert.Equal(CodigosDominio.ViajeYaCerrado, ex.Codigo);
    }

    // --- Pausar (H-05) ---

    [Fact]
    public async Task Pausar_dos_veces_con_la_misma_fecha_crea_una_sola_pausa()
    {
        await Pausar(Inicio.AddHours(1));
        var reintento = await Pausar(Inicio.AddHours(1).AddMilliseconds(300));

        Assert.Single(_uow.ViajePausas.Pausas);
        Assert.Equal(1, _uow.Guardados);
        Assert.Single(reintento.Pausas!);
    }

    [Fact]
    public async Task Pausar_reintentado_despues_de_reanudar_no_abre_otra_pausa()
    {
        await Pausar(Inicio.AddHours(1));
        await Reanudar(Inicio.AddHours(2));

        await Pausar(Inicio.AddHours(1));

        var pausa = Assert.Single(_uow.ViajePausas.Pausas);
        Assert.False(pausa.EstaAbierta);
    }

    [Fact]
    public async Task Pausar_con_otra_pausa_abierta_es_409_YA_EN_PAUSA()
    {
        await Pausar(Inicio.AddHours(1));

        var ex = await Assert.ThrowsAsync<ConflictoDominioException>(() => Pausar(Inicio.AddHours(2)));

        Assert.Equal(CodigosDominio.YaEnPausa, ex.Codigo);
    }

    [Fact]
    public async Task Pausar_un_viaje_cerrado_es_409_VIAJE_NO_EN_CURSO()
    {
        await Finalizar(Fin, 15120m);

        var ex = await Assert.ThrowsAsync<ConflictoDominioException>(() => Pausar(Fin.AddMinutes(10)));

        Assert.Equal(CodigosDominio.ViajeNoEnCurso, ex.Codigo);
    }

    [Fact]
    public async Task Pausar_antes_del_inicio_sigue_siendo_400()
    {
        var ex = await Assert.ThrowsAsync<DomainException>(() => Pausar(Inicio.AddMinutes(-10)));

        Assert.IsNotType<ConflictoDominioException>(ex);
    }

    // --- Reanudar (H-05) ---

    [Fact]
    public async Task Reanudar_dos_veces_con_la_misma_fecha_responde_igual()
    {
        await Pausar(Inicio.AddHours(1));
        await Reanudar(Inicio.AddHours(2));

        var reintento = await Reanudar(Inicio.AddHours(2));

        Assert.Equal(2, _uow.Guardados);
        Assert.NotNull(Assert.Single(reintento.Pausas!).FechaFin);
    }

    [Fact]
    public async Task Reanudar_sin_pausa_es_409_NO_EN_PAUSA()
    {
        var ex = await Assert.ThrowsAsync<ConflictoDominioException>(() => Reanudar(Inicio.AddHours(2)));

        Assert.Equal(CodigosDominio.NoEnPausa, ex.Codigo);
    }

    [Fact]
    public async Task Reanudar_un_viaje_cerrado_es_409_VIAJE_NO_EN_CURSO()
    {
        await Pausar(Inicio.AddHours(1));
        await Finalizar(Fin, 15120m);

        var ex = await Assert.ThrowsAsync<ConflictoDominioException>(() => Reanudar(Fin.AddMinutes(5)));

        Assert.Equal(CodigosDominio.ViajeNoEnCurso, ex.Codigo);
    }

    private Task<Application.Features.Viajes.DTOs.ViajeDto> Finalizar(DateTime fechaFin, decimal kilometraje)
        => new FinalizarViajeCommandHandler(_uow, _uow.Carros, _uow.ViajePausas, _uow.Viajes, MapeadorReal.Crear(), new AlmacenamientoEnMemoria(), _publicador, _operador, _reloj)
            .Handle(new FinalizarViajeCommand(_viaje.ViajeId, fechaFin, null, null, kilometraje), CancellationToken.None);

    private Task<Application.Features.Viajes.DTOs.ViajeDto> Interrumpir(string motivo, DateTime? fechaFin, decimal? kilometraje)
        => new InterrumpirViajeCommandHandler(_uow, _uow.Carros, _uow.ViajePausas, _uow.Viajes, MapeadorReal.Crear(), new AlmacenamientoEnMemoria(), _reloj, _publicador, _operador)
            .Handle(new InterrumpirViajeCommand(_viaje.ViajeId, motivo, fechaFin, null, null, kilometraje), CancellationToken.None);

    private Task<Application.Features.Viajes.DTOs.ViajeDto> Pausar(DateTime fecha)
        => new PausarViajeCommandHandler(_uow, MapeadorReal.Crear(), new AlmacenamientoEnMemoria(), _reloj, _operador)
            .Handle(new PausarViajeCommand(_viaje.ViajeId, fecha, "Comida", null, null), CancellationToken.None);

    private Task<Application.Features.Viajes.DTOs.ViajeDto> Reanudar(DateTime fecha)
        => new ReanudarViajeCommandHandler(_uow, MapeadorReal.Crear(), new AlmacenamientoEnMemoria(), _reloj, _operador)
            .Handle(new ReanudarViajeCommand(_viaje.ViajeId, fecha), CancellationToken.None);
}
