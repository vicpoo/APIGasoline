using APIGasoline.Application.Features.SolicitudesReserva.Commands;
using APIGasoline.Application.Features.SolicitudesReserva.DTOs;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Application.Tests.Features.Auth;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Exceptions;

namespace APIGasoline.Application.Tests.Features.SolicitudesReserva;

/// <summary>
/// H-05: "Dejar carro" (POST /solicitudes-reserva/{id}/liberar) reenviado cuando la respuesta se pierde
/// responde 200 con la reserva liberada, sin registrar otra liberación en la bitácora del carro.
/// </summary>
public class LiberarReservaIdempotenteTests
{
    private static readonly DateTime Fecha = new(2026, 11, 20, 8, 0, 0);

    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly RelojFijo _reloj = new(Fecha.AddDays(1));
    private readonly UsuarioActualFalso _operador = new(Id(20), null) { EmpleadoId = Id(3), EmpresaId = Id(1) };
    private readonly Carro _carro;
    private readonly SolicitudReserva _reserva;

    public LiberarReservaIdempotenteTests()
    {
        _carro = Carro.Crear(Id(1), "Nissan", "NP300", 2023, "Blanco", "DFG-123-A", null, 80m, 15000m, 2026, EstadoCarro.Ocupado);
        _reserva = SolicitudReserva.Crear(Id(1), _carro.CarroId, Id(3), "Visita a cliente");
        _reserva.Aprobar(Id(5), Fecha);

        _uow.Carros.Carros.Add(_carro);
        _uow.SolicitudesReserva.Solicitudes.Add(_reserva);
    }

    [Fact]
    public async Task Liberar_dos_veces_con_la_misma_fecha_registra_una_sola_liberacion()
    {
        await Liberar(Fecha.AddHours(8));
        var reintento = await Liberar(Fecha.AddHours(8));

        Assert.Equal(EstadoSolicitudReserva.Finalizada, reintento.Estado);
        Assert.Single(_uow.CambiosEstatusCarro.Cambios);
        Assert.Equal(1, _uow.Guardados);
        Assert.Equal(EstadoCarro.Disponible, _carro.Estado);
    }

    [Fact]
    public async Task Liberar_sin_fecha_reintentado_mas_tarde_responde_igual()
    {
        await Liberar(null);
        _reloj.UtcNow = _reloj.UtcNow.AddMinutes(3);

        var reintento = await Liberar(null);

        Assert.Equal(EstadoSolicitudReserva.Finalizada, reintento.Estado);
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task Liberar_una_reserva_liberada_en_otro_momento_es_409_RESERVA_NO_APROBADA()
    {
        await Liberar(Fecha.AddHours(8));

        var ex = await Assert.ThrowsAsync<ConflictoDominioException>(() => Liberar(Fecha.AddHours(9)));

        Assert.Equal(CodigosDominio.ReservaNoAprobada, ex.Codigo);
    }

    [Fact]
    public async Task Liberar_una_reserva_cancelada_es_409_RESERVA_NO_APROBADA()
    {
        _reserva.Cancelar(Fecha.AddHours(1));

        var ex = await Assert.ThrowsAsync<ConflictoDominioException>(() => Liberar(null));

        Assert.Equal(CodigosDominio.ReservaNoAprobada, ex.Codigo);
        Assert.Equal(EstadoSolicitudReserva.Cancelada, ex.Datos!["estado"]);
    }

    private Task<SolicitudReservaDto> Liberar(DateTime? fecha)
        => new LiberarSolicitudReservaCommandHandler(_uow, MapeadorReal.Crear(), _reloj, _operador)
            .Handle(new LiberarSolicitudReservaCommand(_reserva.SolicitudReservaId, fecha, null), CancellationToken.None);
}
