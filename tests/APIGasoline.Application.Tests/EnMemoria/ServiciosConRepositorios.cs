using APIGasoline.Application.Features.Auth.Common;
using APIGasoline.Application.Features.Viajes.Common;

namespace APIGasoline.Application.Tests.EnMemoria;

/// <summary>
/// H-12: los servicios que reciben repositorios (no el IUnitOfWork completo), armados con los repositorios
/// en memoria de <see cref="UnidadDeTrabajoEnMemoria"/>. CentrosCosto solo se usa si la prueba manda un
/// centro de costos; si lo hace, debe asignar <see cref="UnidadDeTrabajoEnMemoria.CentrosCosto"/> antes.
/// </summary>
internal static class ServiciosConRepositorios
{
    public static ViajeValidator ViajeValidator(UnidadDeTrabajoEnMemoria uow)
        => new(uow.Empresas, uow.Carros, uow.Empleados, uow.SolicitudesReserva, uow.Viajes, uow.CentrosCosto!);

    public static PerfilUsuarioBuilder Perfiles(UnidadDeTrabajoEnMemoria uow)
        => new(uow.Empleados, uow.Empresas, uow.Roles, uow.Privilegios, MapeadorReal.Crear(), new AlmacenamientoEnMemoria());
}
