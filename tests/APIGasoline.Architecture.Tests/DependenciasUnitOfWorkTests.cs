using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Architecture.Tests;

/// <summary>
/// H-12: un handler recibe solo los repositorios que usa (ICarroRepository, IViajeRepository...) e
/// <see cref="IUnidadDeTrabajo"/> para guardar, no el <see cref="IUnitOfWork"/> con los 27 repositorios.
/// La migración es gradual: <see cref="TodaviaConIUnitOfWork"/> lista los handlers que aún lo reciben y
/// SOLO PUEDE BAJAR.
/// - Un handler nuevo con IUnitOfWork falla: debe recibir sus repositorios.
/// - Un handler de la lista que ya no lo recibe también falla: hay que quitarlo de la lista.
/// Ya migrados: CambiarEstatusCarro, CreateSolicitudReserva, Create/UpdateCargaCombustible,
/// SincronizarViaje, FinalizarViaje, InterrumpirViaje, Login, RefrescarSesion, GetPerfil, GetPrivilegiosUsuario.
/// </summary>
public sealed class DependenciasUnitOfWorkTests
{
    private static readonly HashSet<string> TodaviaConIUnitOfWork =
    [
        "AprobarSolicitudReservaCommandHandler",
        "CambiarPasswordCommandHandler",
        "CancelarSolicitudReservaCommandHandler",
        "CerrarSesionCommandHandler",
        "CerrarSesionUsuarioCommandHandler",
        "CerrarSesionesUsuarioCommandHandler",
        "CompletarUbicacionCargasCommandHandler",
        "ContarNotificacionesNoLeidasQueryHandler",
        "CorregirKilometrajeViajeCommandHandler",
        "CrearRevisionAuditoriaCommandHandler",
        "CreateCarroCommandHandler",
        "CreateCentroCostoCommandHandler",
        "CreateCorporativoCommandHandler",
        "CreateDivisionCommandHandler",
        "CreateEmpleadoCommandHandler",
        "CreateEmpresaCommandHandler",
        "CreateNotificacionCommandHandler",
        "CreatePrivilegioCommandHandler",
        "CreateRolCommandHandler",
        "CreateRolPrivilegioCommandHandler",
        "CreateUsuarioCommandHandler",
        "CreateUsuarioRolCommandHandler",
        "DarDeBajaCarroCommandHandler",
        "DeleteCargaCombustibleCommandHandler",
        "DeleteCarroCommandHandler",
        "DeleteCentroCostoCommandHandler",
        "DeleteCorporativoCommandHandler",
        "DeleteDivisionCommandHandler",
        "DeleteEmpleadoCommandHandler",
        "DeleteEmpresaCommandHandler",
        "DeleteNotificacionCommandHandler",
        "DeletePrivilegioCommandHandler",
        "DeletePuntoRutaCommandHandler",
        "DeleteRolCommandHandler",
        "DeleteRolPrivilegioCommandHandler",
        "DeleteSolicitudReservaCommandHandler",
        "DeleteUsuarioCommandHandler",
        "DeleteUsuarioRolCommandHandler",
        "DeleteViajeCommandHandler",
        "DesactivarDispositivoCommandHandler",
        "DesligarDivisionCommandHandler",
        "DesvincularAsignacionCommandHandler",
        "EliminarFotoEmpleadoCommandHandler",
        "EliminarFotoVehiculoCommandHandler",
        "GetAsignacionesQueryHandler",
        "GetAuditoriaEventoByIdQueryHandler",
        "GetAuditoriaEventosQueryHandler",
        "GetCambioEstatusCarroByIdQueryHandler",
        "GetCambiosEstatusCarroQueryHandler",
        "GetCargaCombustibleByIdQueryHandler",
        "GetCargasCombustibleQueryHandler",
        "GetCarroByIdQueryHandler",
        "GetCarrosQueryHandler",
        "GetCentroCostoByIdQueryHandler",
        "GetCentrosCostoQueryHandler",
        "GetCorporativoByIdQueryHandler",
        "GetCorporativosDeDivisionQueryHandler",
        "GetCorporativosQueryHandler",
        "GetDispositivosByEmpleadoQueryHandler",
        "GetDivisionByIdQueryHandler",
        "GetDivisionesDeCorporativoQueryHandler",
        "GetDivisionesQueryHandler",
        "GetEmpleadoByIdQueryHandler",
        "GetEmpleadoByUsuarioIdQueryHandler",
        "GetEmpleadosQueryHandler",
        "GetEmpresaByIdQueryHandler",
        "GetEmpresasQueryHandler",
        "GetLigaDivisionQueryHandler",
        "GetMapaRutaProcesadaQueryHandler",
        "GetNotificacionByIdQueryHandler",
        "GetNotificacionesQueryHandler",
        "GetOutboxMensajesQueryHandler",
        "GetPrivilegioByIdQueryHandler",
        "GetPrivilegiosQueryHandler",
        "GetPuntoRutaByIdQueryHandler",
        "GetPuntosRutaByViajeQueryHandler",
        "GetReporteFlotaQueryHandler",
        "GetRevisionAuditoriaByIdQueryHandler",
        "GetRevisionCombustibleQueryHandler",
        "GetRevisionesAuditoriaQueryHandler",
        "GetRolByIdQueryHandler",
        "GetRolPrivilegioByIdQueryHandler",
        "GetRolPrivilegiosQueryHandler",
        "GetRolesQueryHandler",
        "GetRutaCompletaViajeQueryHandler",
        "GetRutaProcesadaByViajeQueryHandler",
        "GetRutasConAlertaQueryHandler",
        "GetSesionesUsuarioQueryHandler",
        "GetSolicitudReservaByIdQueryHandler",
        "GetSolicitudesReservaQueryHandler",
        "GetUsuarioByIdQueryHandler",
        "GetUsuarioRolByIdQueryHandler",
        "GetUsuarioRolesQueryHandler",
        "GetUsuariosQueryHandler",
        "GetViajeByIdQueryHandler",
        "GetViajesQueryHandler",
        "IniciarViajeCommandHandler",
        "LiberarSolicitudReservaCommandHandler",
        "LigarDivisionCommandHandler",
        "MarcarNotificacionLeidaCommandHandler",
        "MarcarTodasNotificacionesLeidasCommandHandler",
        "PausarViajeCommandHandler",
        "ProcesarRutaAlModificarViajeHandler",
        "ProcesarRutaViajeCommandHandler",
        "ReanudarViajeCommandHandler",
        "RechazarSolicitudReservaCommandHandler",
        "RegistrarDispositivoCommandHandler",
        "RegistrarLotePuntosRutaCommandHandler",
        "RegistrarResultadoRevisionCommandHandler",
        "ReintentarOutboxMensajeCommandHandler",
        "SembrarDatosDemoCommandHandler",
        "SembrarSeguridadCommandHandler",
        "SubirFotoEmpleadoCommandHandler",
        "SubirFotoEvidenciaCommandHandler",
        "SubirFotoTableroCommandHandler",
        "SubirFotoVehiculoCommandHandler",
        "UpdateCarroCommandHandler",
        "UpdateCentroCostoCommandHandler",
        "UpdateCorporativoCommandHandler",
        "UpdateDivisionCommandHandler",
        "UpdateEmpleadoCommandHandler",
        "UpdateEmpresaCommandHandler",
        "UpdatePrivilegioCommandHandler",
        "UpdateRolCommandHandler",
        "UpdateRolPrivilegioCommandHandler",
        "UpdateUsuarioCommandHandler",
        "UpdateUsuarioRolCommandHandler",
    ];

    [Fact]
    public void Ningun_handler_nuevo_recibe_IUnitOfWork()
    {
        var nuevos = HandlersConIUnitOfWork().Where(n => !TodaviaConIUnitOfWork.Contains(n)).ToList();

        Assert.True(nuevos.Count == 0,
            $"Reciben IUnitOfWork y no están en la lista (inyecta los repositorios que usa e IUnidadDeTrabajo): {string.Join(", ", nuevos)}");
    }

    [Fact]
    public void La_lista_solo_tiene_handlers_que_todavia_lo_reciben()
    {
        var conIUnitOfWork = HandlersConIUnitOfWork().ToHashSet();
        var sobran = TodaviaConIUnitOfWork.Where(n => !conIUnitOfWork.Contains(n)).ToList();

        Assert.True(sobran.Count == 0,
            $"Ya no reciben IUnitOfWork (o ya no existen): quítalos de TodaviaConIUnitOfWork: {string.Join(", ", sobran)}");
    }

    private static IEnumerable<string> HandlersConIUnitOfWork()
        => Ensamblados.Application.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.Name.EndsWith("Handler", StringComparison.Ordinal))
            .Where(t => t.GetConstructors().Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(IUnitOfWork))))
            .Select(t => t.Name);
}
