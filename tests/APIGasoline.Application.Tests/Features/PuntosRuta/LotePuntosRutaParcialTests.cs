using APIGasoline.Application.Common.Outbox;
using APIGasoline.Application.Features.PuntosRuta.Commands;
using APIGasoline.Application.Features.PuntosRuta.DTOs;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Application.Tests.Features.Auth;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Exceptions;

namespace APIGasoline.Application.Tests.Features.PuntosRuta;

/// <summary>
/// H-03: un punto GPS fuera del periodo del viaje ya no rechaza todo el lote: se descarta y se cuenta en
/// FueraDeVentana; los demás se guardan. Las coordenadas inválidas siguen rechazando el lote (400).
/// </summary>
public class LotePuntosRutaParcialTests
{
    private static readonly DateTime Inicio = new(2026, 11, 20, 8, 0, 0);
    private static readonly DateTime Fin = Inicio.AddHours(2);

    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly UsuarioActualFalso _operador = new(Id(20), null) { EmpleadoId = Id(3), EmpresaId = Id(1) };
    private readonly Viaje _viaje = Viaje.Iniciar(Id(1), Id(2), null, Id(3), Inicio, null, null, 15000m, viajeId: Id(10));

    public LotePuntosRutaParcialTests()
    {
        _uow.Viajes.Viajes.Add(_viaje);
    }

    [Fact]
    public async Task Los_puntos_despues_de_que_un_supervisor_cerro_el_viaje_se_descartan_y_los_demas_se_guardan()
    {
        _viaje.Interrumpir("El carro pasó a mantenimiento", Fin, null, null, null);

        var resultado = await Registrar(
            Punto(Fin.AddMinutes(-30)),
            Punto(Fin.AddMinutes(-10)),
            Punto(Fin.AddMinutes(20)),   // el teléfono, sin red, siguió grabando
            Punto(Fin.AddMinutes(40)));

        Assert.Equal(4, resultado.Recibidos);
        Assert.Equal(2, resultado.Insertados);
        Assert.Equal(2, resultado.FueraDeVentana);
        Assert.Equal(0, resultado.Duplicados);
        Assert.Equal(2, _uow.PuntosRuta.Puntos.Count);
    }

    [Fact]
    public async Task Un_lote_completamente_fuera_de_la_ventana_responde_sin_error()
    {
        var resultado = await Registrar(Punto(Inicio.AddMinutes(-30)), Punto(Inicio.AddMinutes(-20)));

        Assert.Equal(0, resultado.Insertados);
        Assert.Equal(2, resultado.FueraDeVentana);
        Assert.Empty(_publicador.Publicadas);
    }

    [Fact]
    public async Task Un_reenvio_del_mismo_lote_cuenta_duplicados_y_no_fuera_de_ventana()
    {
        _viaje.Finalizar(Fin, null, null, 15100m);
        var lote = new[] { Punto(Fin.AddMinutes(-30)), Punto(Fin.AddHours(1)) };

        await Registrar(lote);
        var reenvio = await Registrar(lote);

        Assert.Equal(0, reenvio.Insertados);
        Assert.Equal(1, reenvio.Duplicados);
        Assert.Equal(1, reenvio.FueraDeVentana);
    }

    [Fact]
    public async Task Una_coordenada_invalida_sigue_rechazando_el_lote()
    {
        await Assert.ThrowsAsync<DomainException>(() => Registrar(
            Punto(Inicio.AddMinutes(10)),
            new PuntoRutaNuevoDto(95m, -93.1m, Inicio.AddMinutes(11))));

        Assert.Empty(_uow.PuntosRuta.Puntos);
    }

    private Task<LotePuntosRutaResultadoDto> Registrar(params PuntoRutaNuevoDto[] puntos)
        => new RegistrarLotePuntosRutaCommandHandler(_uow, new RelojFijo(Fin.AddHours(3)), _publicador, _operador, new EsperaInstantanea(), new OutboxSettings { Habilitado = false })
            .Handle(new RegistrarLotePuntosRutaCommand(_viaje.ViajeId, puntos), CancellationToken.None);

    private static PuntoRutaNuevoDto Punto(DateTime momento) => new(16.75m, -93.12m, momento, 5m);
}
