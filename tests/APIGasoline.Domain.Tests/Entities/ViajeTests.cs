using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Exceptions;

namespace APIGasoline.Domain.Tests.Entities;

/// <summary>
/// Ciclo de vida del viaje: iniciar (en curso), finalizar e interrumpir.
/// Solo un viaje en curso se puede cerrar; la fecha y el kilometraje final no pueden ser menores a los iniciales.
/// </summary>
public class ViajeTests
{
    private static readonly DateTime Inicio = new(2026, 10, 5, 8, 30, 0, DateTimeKind.Utc);
    private static readonly DateTime Fin = new(2026, 10, 5, 12, 10, 0, DateTimeKind.Utc);

    // --- Iniciar ---

    [Fact]
    public void Iniciar_DatosValidos_QuedaEnCurso()
    {
        var viaje = ConstruirViaje();

        Assert.Equal(EstadoViaje.EnCurso, viaje.Estado);
        Assert.True(viaje.EstaEnCurso);
        Assert.Null(viaje.FechaFin);
    }

    [Fact]
    public void Iniciar_SinSolicitudDeReserva_SeAcepta()
    {
        var viaje = ConstruirViaje(solicitudReservaId: null);

        Assert.Null(viaje.SolicitudReservaId);
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(1, 1, 0)]
    public void Iniciar_IdsInvalidos_LanzaDomainException(int empresaId, int carroId, int operadorId)
    {
        Assert.Throws<DomainException>(() => ConstruirViaje(empresaId: empresaId, carroId: carroId, operadorId: operadorId));
    }

    // --- UUID generado en el teléfono (offline-first) ---

    [Fact]
    public void Iniciar_ConIdDelTelefono_ConservaEseId()
    {
        var idTelefono = Guid.Parse("3f2b8c1e-9d4a-4e6b-8f1a-2c7d5e9b0a11");

        var viaje = Viaje.Iniciar(Id(1), Id(1), Id(1), Id(1), Inicio, null, null, 15480m, viajeId: idTelefono);

        Assert.Equal(idTelefono, viaje.ViajeId);
    }

    [Fact]
    public void Iniciar_SinIdDelTelefono_GeneraUnoNuevo()
    {
        var viaje = ConstruirViaje();

        Assert.NotEqual(Guid.Empty, viaje.ViajeId);
    }

    [Fact]
    public void Iniciar_IdDelTelefonoVacio_LanzaDomainException()
    {
        Assert.Throws<DomainException>(() =>
            Viaje.Iniciar(Id(1), Id(1), Id(1), Id(1), Inicio, null, null, 15480m, viajeId: Guid.Empty));
    }

    [Fact]
    public void Iniciar_SolicitudReservaCero_LanzaDomainException()
    {
        Assert.Throws<DomainException>(() => ConstruirViaje(solicitudReservaId: 0));
    }

    [Fact]
    public void Iniciar_SinFechaDeInicio_LanzaDomainException()
    {
        Assert.Throws<DomainException>(() => ConstruirViaje(fechaInicio: default(DateTime)));
    }

    [Fact]
    public void Iniciar_KilometrajeNegativo_LanzaDomainException()
    {
        Assert.Throws<DomainException>(() => ConstruirViaje(kilometrajeInicial: -1m));
    }

    [Theory]
    [InlineData(16.75, null)]   // latitud sin longitud
    [InlineData(91.0, -93.11)]  // latitud fuera de rango
    [InlineData(16.75, 181.0)]  // longitud fuera de rango
    public void Iniciar_UbicacionInvalida_LanzaDomainException(double lat, double? lng)
    {
        Assert.Throws<DomainException>(() => ConstruirViaje(lat: (decimal)lat, lng: (decimal?)lng));
    }

    // --- Finalizar ---

    [Fact]
    public void Finalizar_DatosValidos_CalculaDistanciaYQuedaFinalizado()
    {
        var viaje = ConstruirViaje(kilometrajeInicial: 15480m);

        viaje.Finalizar(Fin, 14.905556m, -92.263056m, 15775.40m);

        Assert.Equal(EstadoViaje.Finalizado, viaje.Estado);
        Assert.Equal(295.40m, viaje.DistanciaRecorrida);
        Assert.Equal(Fin, viaje.FechaFin);
    }

    [Fact]
    public void Finalizar_FechaFinAnteriorAlInicio_LanzaDomainException()
    {
        var viaje = ConstruirViaje();

        Assert.Throws<DomainException>(() => viaje.Finalizar(Inicio.AddMinutes(-1), null, null, 15500m));
    }

    [Fact]
    public void Finalizar_KilometrajeFinalMenorAlInicial_LanzaDomainException()
    {
        var viaje = ConstruirViaje(kilometrajeInicial: 15480m);

        Assert.Throws<DomainException>(() => viaje.Finalizar(Fin, null, null, 100m));
    }

    [Fact]
    public void Finalizar_ViajeYaFinalizadoConOtroKilometraje_Lanza409ViajeYaCerrado()
    {
        var viaje = ConstruirViaje();
        viaje.Finalizar(Fin, null, null, 15500m);

        var ex = Assert.Throws<ConflictoDominioException>(() => viaje.Finalizar(Fin, null, null, 15600m));

        Assert.Equal(CodigosDominio.ViajeYaCerrado, ex.Codigo);
        Assert.Equal(EstadoViaje.Finalizado, ex.Datos!["estado"]);
    }

    [Fact]
    public void Finalizar_ViajeInterrumpido_Lanza409ViajeYaCerrado()
    {
        var viaje = ConstruirViaje();
        viaje.Interrumpir("Ponchadura", Fin, null, null, null);

        var ex = Assert.Throws<ConflictoDominioException>(() => viaje.Finalizar(Fin, null, null, 15600m));

        Assert.Equal(CodigosDominio.ViajeYaCerrado, ex.Codigo);
    }

    // --- Reintentos de finalizar / interrumpir (H-01) ---

    [Fact]
    public void YaFinalizadoCon_ElMismoCierre_EsTrue_AunqueLaFechaTraigaMilisegundos()
    {
        var viaje = ConstruirViaje();
        viaje.Finalizar(Fin, null, null, 15500m);

        Assert.True(viaje.YaFinalizadoCon(Fin.AddMilliseconds(400), 15500m));
    }

    [Theory]
    [InlineData(0, 15600)]
    [InlineData(60, 15500)]
    public void YaFinalizadoCon_OtroKilometrajeOOtraFecha_EsFalse(int segundos, int kilometraje)
    {
        var viaje = ConstruirViaje();
        viaje.Finalizar(Fin, null, null, 15500m);

        Assert.False(viaje.YaFinalizadoCon(Fin.AddSeconds(segundos), kilometraje));
    }

    [Fact]
    public void YaFinalizadoCon_ViajeEnCursoOInterrumpido_EsFalse()
    {
        var enCurso = ConstruirViaje();
        var interrumpido = ConstruirViaje();
        interrumpido.Interrumpir("Ponchadura", Fin, null, null, 15500m);

        Assert.False(enCurso.YaFinalizadoCon(Fin, 15500m));
        Assert.False(interrumpido.YaFinalizadoCon(Fin, 15500m));
    }

    [Fact]
    public void YaInterrumpidoCon_ElMismoMotivoKilometrajeYFecha_EsTrue()
    {
        var viaje = ConstruirViaje();
        viaje.Interrumpir("  Ponchadura ", Fin, null, null, 15500m);

        Assert.True(viaje.YaInterrumpidoCon("Ponchadura", Fin, 15500m));
        Assert.True(viaje.YaInterrumpidoCon("Ponchadura", null, 15500m));
    }

    [Fact]
    public void YaInterrumpidoCon_OtroMotivoOFechaOKilometraje_EsFalse()
    {
        var viaje = ConstruirViaje();
        viaje.Interrumpir("Ponchadura", Fin, null, null, null);

        Assert.False(viaje.YaInterrumpidoCon("Falla de motor", Fin, null));
        Assert.False(viaje.YaInterrumpidoCon("Ponchadura", Fin.AddMinutes(1), null));
        Assert.False(viaje.YaInterrumpidoCon("Ponchadura", Fin, 15500m));
    }

    [Fact]
    public void Interrumpir_ViajeFinalizado_Lanza409ViajeYaCerrado()
    {
        var viaje = ConstruirViaje();
        viaje.Finalizar(Fin, null, null, 15500m);

        var ex = Assert.Throws<ConflictoDominioException>(() => viaje.Interrumpir("Ponchadura", Fin, null, null, null));

        Assert.Equal(CodigosDominio.ViajeYaCerrado, ex.Codigo);
    }

    // --- Interrumpir ---

    [Fact]
    public void Interrumpir_ConMotivo_QuedaInterrumpidoConMotivoNormalizado()
    {
        var viaje = ConstruirViaje();

        viaje.Interrumpir("  Ponchadura de llanta  ", Fin, null, null, null);

        Assert.Equal(EstadoViaje.Interrumpido, viaje.Estado);
        Assert.Equal("Ponchadura de llanta", viaje.MotivoInterrupcion);
    }

    [Fact]
    public void Interrumpir_SinKilometrajeFinal_NoCalculaDistancia()
    {
        var viaje = ConstruirViaje();

        viaje.Interrumpir("Ponchadura", Fin, null, null, null);

        Assert.Null(viaje.DistanciaRecorrida);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Interrumpir_SinMotivo_LanzaDomainException(string motivo)
    {
        var viaje = ConstruirViaje();

        Assert.Throws<DomainException>(() => viaje.Interrumpir(motivo, Fin, null, null, null));
    }

    [Fact]
    public void Interrumpir_MotivoMayorA255_LanzaDomainException()
    {
        var viaje = ConstruirViaje();

        Assert.Throws<DomainException>(() => viaje.Interrumpir(new string('x', 256), Fin, null, null, null));
    }

    // --- Fotos del tablero ---

    [Fact]
    public void FotosTablero_ConLlave_SeGuardan()
    {
        var viaje = ConstruirViaje();

        viaje.CambiarFotoTableroInicial(" empresa/1/viaje/1/tablero/inicial-a.jpg ");
        viaje.CambiarFotoTableroFinal("empresa/1/viaje/1/tablero/final-b.jpg");

        Assert.Equal("empresa/1/viaje/1/tablero/inicial-a.jpg", viaje.FotoTableroInicial);
        Assert.Equal("empresa/1/viaje/1/tablero/final-b.jpg", viaje.FotoTableroFinal);
    }

    [Fact]
    public void FotoTablero_LlaveMayorA255_LanzaDomainException()
    {
        var viaje = ConstruirViaje();

        Assert.Throws<DomainException>(() => viaje.CambiarFotoTableroInicial(new string('x', 256)));
    }

    // --- Corrección de kilometraje ---

    [Fact]
    public void CorregirKilometraje_ViajeCerrado_RecalculaDistanciaYQuedaCorregido()
    {
        var viaje = ConstruirViaje(kilometrajeInicial: 15480m);
        viaje.Finalizar(Fin, null, null, 15800m); // se tecleó 15800 en vez de 15580

        viaje.CorregirKilometraje(15480m, 15580m);

        Assert.Equal(15580m, viaje.KilometrajeFinal);
        Assert.Equal(100m, viaje.DistanciaRecorrida);
        Assert.True(viaje.Corregido);
    }

    [Fact]
    public void CorregirKilometraje_ViajeEnCurso_SoloCambiaElInicial()
    {
        var viaje = ConstruirViaje(kilometrajeInicial: 15480m);

        viaje.CorregirKilometraje(15408m, null);

        Assert.Equal(15408m, viaje.KilometrajeInicial);
        Assert.Null(viaje.DistanciaRecorrida);
        Assert.True(viaje.Corregido);
    }

    [Fact]
    public void CorregirKilometraje_FinalEnViajeEnCurso_LanzaDomainException()
    {
        var viaje = ConstruirViaje();

        Assert.Throws<DomainException>(() => viaje.CorregirKilometraje(15480m, 15600m));
    }

    [Fact]
    public void CorregirKilometraje_FinalMenorAlInicial_LanzaDomainException()
    {
        var viaje = ConstruirViaje(kilometrajeInicial: 15480m);
        viaje.Finalizar(Fin, null, null, 15580m);

        Assert.Throws<DomainException>(() => viaje.CorregirKilometraje(15480m, 15400m));
    }

    [Fact]
    public void CorregirKilometraje_SinCambios_LanzaDomainException()
    {
        var viaje = ConstruirViaje(kilometrajeInicial: 15480m);
        viaje.Finalizar(Fin, null, null, 15580m);

        Assert.Throws<DomainException>(() => viaje.CorregirKilometraje(15480m, 15580m));
        Assert.False(viaje.Corregido);
    }

    [Fact]
    public void CorregirKilometraje_BorrarElFinal_LanzaDomainException()
    {
        var viaje = ConstruirViaje(kilometrajeInicial: 15480m);
        viaje.Finalizar(Fin, null, null, 15580m);

        Assert.Throws<DomainException>(() => viaje.CorregirKilometraje(15480m, null));
    }

    private static Viaje ConstruirViaje(
        int empresaId = 1,
        int carroId = 1,
        int? solicitudReservaId = 1,
        int operadorId = 1,
        DateTime? fechaInicio = null,
        decimal? lat = 16.753056m,
        decimal? lng = -93.115556m,
        decimal kilometrajeInicial = 15480m)
        => Viaje.Iniciar(Id(empresaId), Id(carroId), Id(solicitudReservaId), Id(operadorId), fechaInicio ?? Inicio, lat, lng, kilometrajeInicial);
}
