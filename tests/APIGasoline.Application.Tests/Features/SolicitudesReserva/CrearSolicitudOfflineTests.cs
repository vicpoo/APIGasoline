using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Outbox;
using APIGasoline.Application.Features.SolicitudesReserva.Commands;
using APIGasoline.Application.Features.SolicitudesReserva.DTOs;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Application.Tests.Features.Auth;
using APIGasoline.Domain.Entities;

namespace APIGasoline.Application.Tests.Features.SolicitudesReserva;

/// <summary>
/// H-06: si el POST de una solicitud se guardó y la respuesta se perdió, reenviarla con el mismo UUID regresa
/// la misma solicitud. Sin UUID, el 409 de "ya tiene una pendiente" trae el id de esa solicitud.
/// </summary>
public class CrearSolicitudOfflineTests
{
    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly Empresa _empresa = Empresa.Crear("Empresa de prueba");
    private readonly Carro _carro;
    private readonly Empleado _operador;

    public CrearSolicitudOfflineTests()
    {
        _carro = Carro.Crear(_empresa.EmpresaId, "Nissan", "NP300", 2023, "Blanco", "DFG-123-A", null, 80m, 15000m, 2026);
        _operador = Empleado.Crear(_empresa.EmpresaId, Id(20), "Operador de prueba", fotoLicencia: "licencias/operador.jpg");

        _uow.Empresas.Empresas.Add(_empresa);
        _uow.Carros.Carros.Add(_carro);
        _uow.Empleados.Empleados.Add(_operador);
    }

    [Fact]
    public async Task Reenviar_con_el_mismo_id_regresa_la_misma_solicitud()
    {
        var existente = SolicitudReserva.Crear(_empresa.EmpresaId, _carro.CarroId, _operador.EmpleadoId, "Visita", Id(70));
        _uow.SolicitudesReserva.Solicitudes.Add(existente);

        var reintento = await Crear(Id(70));

        Assert.Equal(Id(70), reintento.SolicitudReservaId);
        Assert.Single(_uow.SolicitudesReserva.Solicitudes);
        Assert.Equal(0, _uow.Guardados);
    }

    [Fact]
    public async Task Un_id_que_ya_es_de_otra_solicitud_es_409_ID_DUPLICADO()
    {
        _uow.SolicitudesReserva.Solicitudes.Add(SolicitudReserva.Crear(_empresa.EmpresaId, _carro.CarroId, Id(99), "Otra", Id(70)));

        var ex = await Assert.ThrowsAsync<ConflictException>(() => Crear(Id(70)));

        Assert.Equal(CodigosConflicto.IdDuplicado, ex.Codigo);
    }

    [Fact]
    public async Task Sin_id_y_con_una_pendiente_el_409_trae_el_id_de_la_pendiente()
    {
        var pendiente = SolicitudReserva.Crear(_empresa.EmpresaId, _carro.CarroId, _operador.EmpleadoId, "Visita");
        _uow.SolicitudesReserva.Solicitudes.Add(pendiente);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => Crear(null));

        Assert.Equal(CodigosConflicto.SolicitudPendiente, ex.Codigo);
        Assert.Equal(pendiente.SolicitudReservaId, ex.Datos!["solicitudReservaId"]);
    }

    private Task<SolicitudReservaDto> Crear(Guid? solicitudId)
    {
        var reloj = new RelojFijo(new DateTime(2026, 11, 20, 10, 0, 0));
        var handler = new CreateSolicitudReservaCommandHandler(_uow, _uow.Carros, _uow.Empleados, _uow.Empresas, _uow.SolicitudesReserva, MapeadorReal.Crear(), new NotificadorPush(_uow, reloj), new AlmacenamientoEnMemoria());

        return handler.Handle(new CreateSolicitudReservaCommand(_empresa.EmpresaId, _carro.CarroId, _operador.EmpleadoId, "Visita", solicitudId), CancellationToken.None);
    }
}
