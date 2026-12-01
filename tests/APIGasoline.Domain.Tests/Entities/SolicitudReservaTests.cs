using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Exceptions;

namespace APIGasoline.Domain.Tests.Entities;

/// <summary>
/// Flujo de la solicitud de reserva: nace pendiente; solo una pendiente se aprueba o rechaza;
/// nadie resuelve su propia solicitud; rechazar exige motivo; se cancela si está pendiente o aprobada.
/// </summary>
public class SolicitudReservaTests
{
    private static readonly Guid Solicitante = Id(1);
    private static readonly Guid Confirmador = Id(2);
    private static readonly DateTime Fecha = new(2026, 10, 5, 9, 0, 0, DateTimeKind.Utc);

    // --- Crear ---

    [Fact]
    public void Crear_DatosValidos_QuedaPendiente()
    {
        var solicitud = ConstruirSolicitud();

        Assert.Equal(EstadoSolicitudReserva.Pendiente, solicitud.Estado);
        Assert.True(solicitud.EstaPendiente);
        Assert.Null(solicitud.EmpleadoConfirmadorId);
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(1, 1, 0)]
    public void Crear_IdsInvalidos_LanzaDomainException(int empresaId, int carroId, int solicitanteId)
    {
        Assert.Throws<DomainException>(() => SolicitudReserva.Crear(Id(empresaId), Id(carroId), Id(solicitanteId), "Visita a cliente"));
    }

    // --- Motivo de la solicitud (v8) ---

    [Fact]
    public void Crear_ConMotivo_LoGuardaSinEspacios()
    {
        var solicitud = SolicitudReserva.Crear(Id(1), Id(1), Solicitante, "  Entrega en Tapachula  ");

        Assert.Equal("Entrega en Tapachula", solicitud.MotivoSolicitud);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Crear_SinMotivo_LanzaDomainException(string? motivo)
    {
        Assert.Throws<DomainException>(() => SolicitudReserva.Crear(Id(1), Id(1), Solicitante, motivo!));
    }

    [Fact]
    public void Crear_MotivoDeMasDe255_LanzaDomainException()
    {
        Assert.Throws<DomainException>(() => SolicitudReserva.Crear(Id(1), Id(1), Solicitante, new string('a', 256)));
    }

    [Fact]
    public void Resolver_NoCambiaElMotivoDeLaSolicitud()
    {
        var solicitud = ConstruirSolicitud();

        solicitud.Rechazar(Confirmador, Fecha, "Carro reservado");

        Assert.Equal("Visita a cliente", solicitud.MotivoSolicitud);
        Assert.Equal("Carro reservado", solicitud.MotivoResolucion);
    }

    // --- Aprobar ---

    [Fact]
    public void Aprobar_Pendiente_QuedaAprobadaConConfirmadorYFecha()
    {
        var solicitud = ConstruirSolicitud();

        solicitud.Aprobar(Confirmador, Fecha, "  Viaje a Tapachula  ");

        Assert.Equal(EstadoSolicitudReserva.Aprobada, solicitud.Estado);
        Assert.Equal(Confirmador, solicitud.EmpleadoConfirmadorId);
        Assert.Equal(Fecha, solicitud.FechaResolucion);
        Assert.Equal("Viaje a Tapachula", solicitud.MotivoResolucion);
    }

    [Fact]
    public void Aprobar_SinMotivo_SeAcepta()
    {
        var solicitud = ConstruirSolicitud();

        solicitud.Aprobar(Confirmador, Fecha);

        Assert.True(solicitud.EstaAprobada);
        Assert.Null(solicitud.MotivoResolucion);
    }

    [Fact]
    public void Aprobar_PropiaSolicitud_LanzaDomainException()
    {
        var solicitud = ConstruirSolicitud();

        Assert.Throws<DomainException>(() => solicitud.Aprobar(Solicitante, Fecha));
    }

    [Fact]
    public void Aprobar_ConfirmadorCero_LanzaDomainException()
    {
        var solicitud = ConstruirSolicitud();

        Assert.Throws<DomainException>(() => solicitud.Aprobar(Guid.Empty, Fecha));
    }

    [Fact]
    public void Aprobar_YaAprobada_LanzaDomainException()
    {
        var solicitud = ConstruirSolicitud();
        solicitud.Aprobar(Confirmador, Fecha);

        Assert.Throws<DomainException>(() => solicitud.Aprobar(Confirmador, Fecha));
    }

    [Fact]
    public void Aprobar_Rechazada_LanzaDomainException()
    {
        var solicitud = ConstruirSolicitud();
        solicitud.Rechazar(Confirmador, Fecha, "No hay viajes programados");

        Assert.Throws<DomainException>(() => solicitud.Aprobar(Confirmador, Fecha));
    }

    // --- Rechazar ---

    [Fact]
    public void Rechazar_ConMotivo_QuedaRechazada()
    {
        var solicitud = ConstruirSolicitud();

        solicitud.Rechazar(Confirmador, Fecha, "No hay viajes programados");

        Assert.Equal(EstadoSolicitudReserva.Rechazada, solicitud.Estado);
        Assert.Equal("No hay viajes programados", solicitud.MotivoResolucion);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rechazar_SinMotivo_LanzaDomainException(string motivo)
    {
        var solicitud = ConstruirSolicitud();

        Assert.Throws<DomainException>(() => solicitud.Rechazar(Confirmador, Fecha, motivo));
    }

    [Fact]
    public void Rechazar_PropiaSolicitud_LanzaDomainException()
    {
        var solicitud = ConstruirSolicitud();

        Assert.Throws<DomainException>(() => solicitud.Rechazar(Solicitante, Fecha, "Motivo"));
    }

    [Fact]
    public void Rechazar_MotivoMayorA255_LanzaDomainException()
    {
        var solicitud = ConstruirSolicitud();

        Assert.Throws<DomainException>(() => solicitud.Rechazar(Confirmador, Fecha, new string('x', 256)));
    }

    // --- Cancelar ---

    [Fact]
    public void Cancelar_Pendiente_QuedaCancelada()
    {
        var solicitud = ConstruirSolicitud();

        solicitud.Cancelar(Fecha, "Ya no se necesita");

        Assert.Equal(EstadoSolicitudReserva.Cancelada, solicitud.Estado);
        Assert.Equal(Fecha, solicitud.FechaResolucion);
    }

    [Fact]
    public void Cancelar_Aprobada_QuedaCancelada()
    {
        var solicitud = ConstruirSolicitud();
        solicitud.Aprobar(Confirmador, Fecha);

        solicitud.Cancelar(Fecha.AddHours(1));

        Assert.Equal(EstadoSolicitudReserva.Cancelada, solicitud.Estado);
    }

    [Fact]
    public void Cancelar_Rechazada_LanzaDomainException()
    {
        var solicitud = ConstruirSolicitud();
        solicitud.Rechazar(Confirmador, Fecha, "Motivo");

        Assert.Throws<DomainException>(() => solicitud.Cancelar(Fecha));
    }

    [Fact]
    public void Cancelar_YaCancelada_LanzaDomainException()
    {
        var solicitud = ConstruirSolicitud();
        solicitud.Cancelar(Fecha);

        Assert.Throws<DomainException>(() => solicitud.Cancelar(Fecha));
    }

    // --- Finalizar (liberar el carro, HU-USO-04) ---

    [Fact]
    public void Finalizar_ReservaAprobada_QuedaFinalizadaConFechaYObservaciones()
    {
        var solicitud = ConstruirSolicitud();
        solicitud.Aprobar(Confirmador, Fecha);

        solicitud.Finalizar(Fecha.AddDays(2), "  Se entrega con el tanque a la mitad  ");

        Assert.Equal(EstadoSolicitudReserva.Finalizada, solicitud.Estado);
        Assert.Equal(Fecha.AddDays(2), solicitud.FechaLiberacion);
        Assert.Equal("Se entrega con el tanque a la mitad", solicitud.ObservacionesLiberacion);
    }

    [Fact]
    public void Finalizar_ReservaPendiente_Lanza409ReservaNoAprobada()
    {
        var solicitud = ConstruirSolicitud();

        var ex = Assert.Throws<ConflictoDominioException>(() => solicitud.Finalizar(Fecha));

        Assert.Equal(CodigosDominio.ReservaNoAprobada, ex.Codigo);
        Assert.Equal(EstadoSolicitudReserva.Pendiente, ex.Datos!["estado"]);
    }

    // --- Reintento de liberar (H-05) ---

    [Fact]
    public void YaLiberadaCon_LaMismaFechaOSinFecha_EsTrue()
    {
        var solicitud = SolicitudAprobada();
        solicitud.Finalizar(Fecha.AddDays(2));

        Assert.True(solicitud.YaLiberadaCon(Fecha.AddDays(2).AddMilliseconds(200)));
        Assert.True(solicitud.YaLiberadaCon(null));
        Assert.False(solicitud.YaLiberadaCon(Fecha.AddDays(3)));
    }

    [Fact]
    public void YaLiberadaCon_ReservaAprobadaOCancelada_EsFalse()
    {
        var aprobada = SolicitudAprobada();
        var cancelada = SolicitudAprobada();
        cancelada.Cancelar(Fecha.AddDays(1));

        Assert.False(aprobada.YaLiberadaCon(null));
        Assert.False(cancelada.YaLiberadaCon(null));
    }

    [Fact]
    public void Finalizar_ObservacionesMayoresA500_LanzaDomainException()
    {
        var solicitud = ConstruirSolicitud();
        solicitud.Aprobar(Confirmador, Fecha);

        Assert.Throws<DomainException>(() => solicitud.Finalizar(Fecha, new string('x', 501)));
    }

    [Fact]
    public void Finalizar_YaFinalizada_NoSePuedeCancelar()
    {
        var solicitud = ConstruirSolicitud();
        solicitud.Aprobar(Confirmador, Fecha);
        solicitud.Finalizar(Fecha.AddDays(1));

        Assert.Throws<DomainException>(() => solicitud.Cancelar(Fecha.AddDays(2)));
    }

    // --- UUID del teléfono (H-06) ---

    [Fact]
    public void Crear_ConIdDelTelefono_LoConserva()
    {
        var solicitud = SolicitudReserva.Crear(Id(1), Id(1), Solicitante, "Visita", Id(77));

        Assert.Equal(Id(77), solicitud.SolicitudReservaId);
    }

    [Fact]
    public void Crear_ConIdVacio_LanzaDomainException()
        => Assert.Throws<DomainException>(() => SolicitudReserva.Crear(Id(1), Id(1), Solicitante, "Visita", Guid.Empty));

    // --- Reserva vigente al iniciar un viaje (H-07) ---

    [Fact]
    public void PermitiaIniciarViajeEn_Aprobada_EsTrue()
        => Assert.True(SolicitudAprobada().PermitiaIniciarViajeEn(Fecha.AddDays(5)));

    [Fact]
    public void PermitiaIniciarViajeEn_LiberadaDespuesDelInicio_EsTrue_YAntes_EsFalse()
    {
        var solicitud = SolicitudAprobada();
        solicitud.Finalizar(Fecha.AddHours(5));

        Assert.True(solicitud.PermitiaIniciarViajeEn(Fecha.AddHours(4)));
        Assert.False(solicitud.PermitiaIniciarViajeEn(Fecha.AddHours(5)));
        Assert.False(solicitud.PermitiaIniciarViajeEn(Fecha.AddHours(6)));
    }

    [Fact]
    public void PermitiaIniciarViajeEn_CanceladaDespuesDeAprobada_DependeDeLaFecha()
    {
        var solicitud = SolicitudAprobada();
        solicitud.Cancelar(Fecha.AddHours(5));

        Assert.True(solicitud.PermitiaIniciarViajeEn(Fecha.AddHours(4)));
        Assert.False(solicitud.PermitiaIniciarViajeEn(Fecha.AddHours(6)));
    }

    [Fact]
    public void PermitiaIniciarViajeEn_PendienteCanceladaSinAprobarORechazada_EsFalse()
    {
        var pendiente = ConstruirSolicitud();
        var canceladaSinAprobar = ConstruirSolicitud();
        canceladaSinAprobar.Cancelar(Fecha.AddHours(5));
        var rechazada = ConstruirSolicitud();
        rechazada.Rechazar(Confirmador, Fecha, "Sin carros");

        Assert.False(pendiente.PermitiaIniciarViajeEn(Fecha.AddHours(1)));
        Assert.False(canceladaSinAprobar.PermitiaIniciarViajeEn(Fecha.AddHours(1)));
        Assert.False(rechazada.PermitiaIniciarViajeEn(Fecha.AddHours(1)));
    }

    private static SolicitudReserva ConstruirSolicitud(int empresaId = 1, int carroId = 1)
        => SolicitudReserva.Crear(Id(empresaId), Id(carroId), Solicitante, "Visita a cliente");

    private static SolicitudReserva SolicitudAprobada()
    {
        var solicitud = ConstruirSolicitud();
        solicitud.Aprobar(Confirmador, Fecha);
        return solicitud;
    }
}
