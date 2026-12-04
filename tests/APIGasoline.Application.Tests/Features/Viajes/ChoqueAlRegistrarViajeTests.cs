using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Features.Viajes.Common;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Domain.Entities;

namespace APIGasoline.Application.Tests.Features.Viajes;

/// <summary>
/// H-20: el guardado de un viaje nuevo chocó con otra petición simultánea (el índice único lo rechazó).
/// En lugar del 409 genérico del índice, se responde como reintento, como VIAJE_EN_CURSO con el id del
/// otro viaje, o como 503 para repetir.
/// </summary>
public class ChoqueAlRegistrarViajeTests
{
    private static readonly DateTime Inicio = new(2026, 11, 20, 8, 0, 0);

    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly Carro _carro = Carro.Crear(Id(1), "Nissan", "NP300", 2023, "Blanco", "DFG-123-A", null, 80m, 15000m, 2026);

    [Fact]
    public async Task El_mismo_viaje_guardado_por_otro_reintento_se_regresa()
    {
        var nuevo = Viaje(viajeId: Id(10));
        var guardadoPorElOtro = Viaje(viajeId: Id(10));
        _uow.Viajes.Viajes.Add(guardadoPorElOtro);

        var resultado = await Resolver(nuevo);

        Assert.Same(guardadoPorElOtro, resultado);
    }

    [Fact]
    public async Task El_mismo_id_con_otro_operador_es_ID_DUPLICADO()
    {
        _uow.Viajes.Viajes.Add(Viaje(viajeId: Id(10), operador: Id(4)));

        var ex = await Assert.ThrowsAsync<ConflictException>(() => Resolver(Viaje(viajeId: Id(10))));

        Assert.Equal(CodigosConflicto.IdDuplicado, ex.Codigo);
    }

    [Fact]
    public async Task Otro_viaje_en_curso_en_el_carro_es_VIAJE_EN_CURSO_con_su_id()
    {
        var otro = Viaje(viajeId: Id(11), operador: Id(4));
        _uow.Viajes.Viajes.Add(otro);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => Resolver(Viaje(viajeId: Id(10))));

        Assert.Equal(CodigosConflicto.ViajeEnCurso, ex.Codigo);
        Assert.Equal(otro.ViajeId, ex.Datos!["viajeId"]);
        Assert.Equal(Id(4), ex.Datos["empleadoOperadorId"]);
    }

    [Fact]
    public async Task Sin_otro_viaje_que_explique_el_choque_pide_reintentar()
        => await Assert.ThrowsAsync<ReintentarMasTardeException>(() => Resolver(Viaje(viajeId: Id(10))));

    [Fact]
    public async Task Un_viaje_ya_cerrado_no_choca_con_el_viaje_en_curso_del_carro()
    {
        _uow.Viajes.Viajes.Add(Viaje(viajeId: Id(11), operador: Id(4)));
        var cerrado = Viaje(viajeId: Id(10));
        cerrado.Finalizar(Inicio.AddHours(1), null, null, 15050m);

        await Assert.ThrowsAsync<ReintentarMasTardeException>(() => Resolver(cerrado));
    }

    [Fact]
    public void Un_repositorio_que_la_prueba_no_asigno_dice_cual_falta()
    {
        Domain.Interfaces.IUnitOfWork unidad = _uow;

        var ex = Assert.Throws<InvalidOperationException>(() => unidad.CentrosCosto);

        Assert.Contains("ICentroCostoRepository", ex.Message);
    }

    private Task<Viaje> Resolver(Viaje nuevo)
        => ServiciosConRepositorios.ViajeValidator(_uow).ResolverChoqueAlRegistrarAsync(nuevo, _carro, CancellationToken.None);

    private Viaje Viaje(Guid viajeId, Guid? operador = null)
        => Domain.Entities.Viaje.Iniciar(Id(1), _carro.CarroId, null, operador ?? Id(3), Inicio, null, null, 15000m, viajeId: viajeId);
}
