using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Outbox;
using APIGasoline.Application.Features.CargasCombustible.Commands;
using APIGasoline.Application.Features.CargasCombustible.DTOs;
using APIGasoline.Application.Features.PuntosRuta.Commands;
using APIGasoline.Application.Features.PuntosRuta.DTOs;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Application.Tests.Features.Auth;
using APIGasoline.Domain.Entities;

namespace APIGasoline.Application.Tests.Escenarios;

/// <summary>
/// Escenarios de lo que registra la app móvil durante un viaje, corriendo los handlers reales
/// (RegistrarLotePuntosRuta y CreateCargaCombustible) sobre la unidad de trabajo en memoria.
/// H-29: antes estas pruebas armaban a mano los mismos pasos que el handler (deduplicador, ventana,
/// capacidad del tanque); si el handler cambiaba de orden o dejaba de llamar a uno, seguían pasando.
/// Criterios: idempotencia de los lotes GPS y aceptación de registros offline dentro de la ventana.
/// </summary>
public class RegistroViajeEscenariosTests
{
    private static readonly DateTime Inicio = new(2026, 10, 5, 8, 30, 0);
    private static readonly DateTime Fin = new(2026, 10, 5, 12, 10, 0);
    private static readonly DateTime Ahora = new(2026, 10, 5, 9, 0, 0);

    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly Empresa _empresa = Empresa.Crear("Empresa de prueba");
    private readonly Empleado _operador;
    private readonly Viaje _viaje;

    public RegistroViajeEscenariosTests()
    {
        _operador = Empleado.Crear(_empresa.EmpresaId, Id(20), "Operador de prueba");
        var carro = Carro.Crear(_empresa.EmpresaId, "Nissan", "NP300", 2023, "Blanco", "DFG-123-A", null, 80m, 15000m, 2026);
        _viaje = Viaje.Iniciar(_empresa.EmpresaId, carro.CarroId, null, _operador.EmpleadoId, Inicio, null, null, 15000m);

        _uow.Empresas.Empresas.Add(_empresa);
        _uow.Empleados.Empleados.Add(_operador);
        _uow.Carros.Carros.Add(carro);
        _uow.Viajes.Viajes.Add(_viaje);
    }

    // --- Idempotencia: la app reenvía el lote después de un corte de conexión ---

    [Fact]
    public async Task ReenvioTrasCorte_LoteConPuntosViejosYNuevos_SoloSeGuardanLosNuevos()
    {
        var primero = await RegistrarPuntos(Lote(Inicio, cantidad: 3));

        // La respuesta no llegó al teléfono: reenvía los 3 puntos y agrega 2 más
        var segundo = await RegistrarPuntos(Lote(Inicio, cantidad: 5));

        Assert.Equal(3, primero.Insertados);
        Assert.Equal(2, segundo.Insertados);
        Assert.Equal(3, segundo.Duplicados);
        Assert.Equal(5, _uow.PuntosRuta.Puntos.Count);
    }

    [Fact]
    public async Task ReenvioTrasCorte_MismoLoteTresVeces_LaRutaNoSeDuplica()
    {
        var lote = Lote(Inicio, cantidad: 4);

        await RegistrarPuntos(lote);
        await RegistrarPuntos(lote);
        await RegistrarPuntos(lote);

        Assert.Equal(4, _uow.PuntosRuta.Puntos.Count);
    }

    // --- Puntos GPS fuera de la ventana del viaje ---

    [Fact]
    public async Task PuntosDeUnViajeEnCurso_UnoConElRelojAdelantado_SeDescartaYElOtroSeGuarda()
    {
        var resultado = await RegistrarPuntos(
            Punto(Inicio.AddMinutes(10)),
            Punto(Ahora.AddMinutes(20)));  // el teléfono tiene el reloj 20 min adelantado

        Assert.Equal(1, resultado.Insertados);
        Assert.Equal(1, resultado.FueraDeVentana);
    }

    // --- Carga registrada offline y subida después de finalizar el viaje ---

    [Fact]
    public async Task CargaOffline_SubidaDespuesDeFinalizar_DentroDeLaVentana_SeAcepta()
    {
        _viaje.Finalizar(Fin, null, null, 15140m);
        _reloj.UtcNow = Fin.AddHours(5);

        var carga = await RegistrarCarga(litros: 45.30m, fecha: Fin.AddMinutes(3));

        Assert.Equal(45.30m, carga.Litros);
        Assert.Single(_uow.CargasCombustible.Cargas);
    }

    [Fact]
    public async Task CargaOffline_ConFechaPosteriorAlFinMasTolerancia_SeRechaza()
    {
        _viaje.Finalizar(Fin, null, null, 15140m);
        _reloj.UtcNow = Fin.AddHours(5);

        await Assert.ThrowsAsync<BadRequestException>(() => RegistrarCarga(fecha: Fin.AddMinutes(6)));

        Assert.Empty(_uow.CargasCombustible.Cargas);
    }

    [Fact]
    public async Task CargaValidaEnFecha_PeroMayorAlTanque_SeRechazaPorCapacidad()
    {
        var ex = await Assert.ThrowsAsync<BadRequestException>(() => RegistrarCarga(litros: 95m, fecha: Inicio.AddMinutes(20)));

        Assert.Contains("capacidad del tanque", ex.Message);
        Assert.Empty(_uow.CargasCombustible.Cargas);
    }

    private Task<LotePuntosRutaResultadoDto> RegistrarPuntos(params PuntoRutaNuevoDto[] puntos)
        => new RegistrarLotePuntosRutaCommandHandler(_uow, _reloj, _publicador, Operador(), new EsperaInstantanea(), new OutboxSettings { Habilitado = false })
            .Handle(new RegistrarLotePuntosRutaCommand(_viaje.ViajeId, puntos), CancellationToken.None);

    private Task<CargaCombustibleDto> RegistrarCarga(decimal litros = 45.30m, DateTime? fecha = null)
        => new CreateCargaCombustibleCommandHandler(_uow, _uow.CargasCombustible, _uow.Carros, _uow.CentrosCosto!, _uow.Viajes, MapeadorReal.Crear(), _reloj, new AlmacenamientoEnMemoria(), _publicador, Operador())
            .Handle(new CreateCargaCombustibleCommand(_viaje.ViajeId, litros, 1087.20m, ArchivosPrueba.Jpeg(), fecha ?? Inicio, null, null),
                CancellationToken.None);

    private UsuarioActualFalso Operador()
        => new(_operador.UsuarioId, null) { EmpleadoId = _operador.EmpleadoId, EmpresaId = _empresa.EmpresaId };

    // Puntos cada 30 segundos a partir de "desde"
    private static PuntoRutaNuevoDto[] Lote(DateTime desde, int cantidad)
        => Enumerable.Range(0, cantidad).Select(i => Punto(desde.AddSeconds(30 * i))).ToArray();

    private static PuntoRutaNuevoDto Punto(DateTime momento) => new(16.753056m, -93.115556m, momento, 5m);
}
