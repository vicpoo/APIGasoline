using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Outbox;
using APIGasoline.Application.Features.PuntosRuta.Commands;
using APIGasoline.Application.Features.PuntosRuta.DTOs;
using APIGasoline.Application.Features.RutasProcesadas.Common;
using APIGasoline.Application.Features.RutasProcesadas.Notifications;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Application.Tests.Features.Auth;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Outbox;

namespace APIGasoline.Application.Tests.Features.PuntosRuta;

/// <summary>
/// H-04: el costo de un lote GPS ya no crece con el tamaño del viaje.
/// - Para deduplicar se lee solo el rango de fechas del lote.
/// - En un viaje cerrado, el recálculo de la ruta se programa UNA vez en el outbox para todos los lotes
///   de la sincronización, en lugar de correr dentro de cada petición.
/// </summary>
public class CostoLoteGpsTests
{
    private static readonly DateTime Inicio = new(2026, 11, 20, 8, 0, 0);
    private static readonly DateTime Fin = Inicio.AddHours(8);
    private static readonly DateTime Ahora = Fin.AddHours(3);

    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly EsperaInstantanea _espera = new();
    private readonly UsuarioActualFalso _operador = new(Id(20), null) { EmpleadoId = Id(3), EmpresaId = Id(1) };
    private readonly Viaje _viaje = Viaje.Iniciar(Id(1), Id(2), null, Id(3), Inicio, null, null, 15000m, viajeId: Id(10));

    public CostoLoteGpsTests()
    {
        _uow.Viajes.Viajes.Add(_viaje);
    }

    [Fact]
    public async Task Para_deduplicar_lee_solo_el_rango_del_lote()
    {
        var lote = Lote(Inicio.AddHours(2), cantidad: 60);

        await Registrar(lote);

        var rango = Assert.Single(_uow.PuntosRuta.RangosLeidos);
        Assert.Equal(Inicio.AddHours(2), rango.Desde);
        Assert.Equal(Inicio.AddHours(2).AddSeconds(59), rango.Hasta);
    }

    [Fact]
    public async Task Varios_lotes_de_un_viaje_cerrado_programan_un_solo_recalculo_en_el_outbox()
    {
        _viaje.Finalizar(Fin, null, null, 15100m);

        await Registrar(Lote(Inicio.AddHours(1), 100));
        await Registrar(Lote(Inicio.AddHours(2), 100));
        await Registrar(Lote(Inicio.AddHours(3), 100));

        var mensaje = Assert.Single(_uow.OutboxMensajes.Mensajes);
        Assert.Equal(TiposOutbox.ProcesarRuta, mensaje.Tipo);
        Assert.Equal(_viaje.ViajeId, mensaje.AgregadoId);
        Assert.Equal(_viaje.ViajeId, ProgramacionRuta.LeerViajeId(mensaje.Payload));
        Assert.Equal(Ahora.AddSeconds(15), mensaje.ProximoIntento);
        Assert.DoesNotContain(_publicador.Publicadas, n => n is RutaViajeModificadaNotification);
    }

    [Fact]
    public async Task Un_lote_sin_puntos_nuevos_no_programa_nada()
    {
        _viaje.Finalizar(Fin, null, null, 15100m);
        var lote = Lote(Inicio.AddHours(1), 10);
        await Registrar(lote);
        _uow.OutboxMensajes.Mensajes.Clear();

        var reenvio = await Registrar(lote);

        Assert.Equal(0, reenvio.Insertados);
        Assert.Empty(_uow.OutboxMensajes.Mensajes);
    }

    [Fact]
    public async Task Con_el_worker_apagado_se_recalcula_como_antes()
    {
        _viaje.Finalizar(Fin, null, null, 15100m);

        await Registrar(Lote(Inicio.AddHours(1), 10), new OutboxSettings { Habilitado = false });

        Assert.Empty(_uow.OutboxMensajes.Mensajes);
        Assert.Contains(_publicador.Publicadas, n => n is RutaViajeModificadaNotification);
    }

    [Fact]
    public async Task Un_viaje_en_curso_no_programa_el_recalculo()
    {
        await Registrar(Lote(Inicio.AddHours(1), 10));

        Assert.Empty(_uow.OutboxMensajes.Mensajes);
    }

    [Fact]
    public async Task Si_choca_reintenta_con_la_espera_inyectada_y_programa_una_sola_vez()
    {
        _viaje.Finalizar(Fin, null, null, 15100m);
        _uow.ChocarAlGuardar = true;
        _uow.AlChocar = () =>
        {
            // La unidad de trabajo real descarta lo que se agregó en ese intento
            _uow.PuntosRuta.Puntos.Clear();
            _uow.OutboxMensajes.Mensajes.Clear();
        };

        var resultado = await Registrar(Lote(Inicio.AddHours(1), 10));

        Assert.Equal(10, resultado.Insertados);
        Assert.Equal([2], _espera.Intentos);
        Assert.Single(_uow.OutboxMensajes.Mensajes);
    }

    [Fact]
    public async Task Si_sigue_chocando_responde_503_sin_esperar_de_verdad()
    {
        _uow.ChocarAlGuardar = true;
        _uow.AlChocar = SiempreChoca;

        await Assert.ThrowsAsync<ReintentarMasTardeException>(() => Registrar(Lote(Inicio.AddHours(1), 10)));

        Assert.Equal([2, 3, 4], _espera.Intentos);

        void SiempreChoca()
        {
            _uow.PuntosRuta.Puntos.Clear();
            _uow.ChocarAlGuardar = true;
            _uow.AlChocar = SiempreChoca;
        }
    }

    private Task<LotePuntosRutaResultadoDto> Registrar(IReadOnlyList<PuntoRutaNuevoDto> puntos, OutboxSettings? outbox = null)
        => new RegistrarLotePuntosRutaCommandHandler(_uow, new RelojFijo(Ahora), _publicador, _operador, _espera, outbox ?? new OutboxSettings())
            .Handle(new RegistrarLotePuntosRutaCommand(_viaje.ViajeId, puntos), CancellationToken.None);

    /// <summary>Un punto por segundo desde <paramref name="desde"/>.</summary>
    private static List<PuntoRutaNuevoDto> Lote(DateTime desde, int cantidad)
        => Enumerable.Range(0, cantidad)
            .Select(i => new PuntoRutaNuevoDto(16.75m + i * 0.0001m, -93.12m, desde.AddSeconds(i), 5m))
            .ToList();
}
