namespace APIGasoline.Domain.Interfaces;

/// <summary>
/// Acceso a todos los repositorios más guardar y transacciones (<see cref="IUnidadDeTrabajo"/>).
/// H-12: los handlers nuevos o migrados NO lo usan: reciben solo los repositorios que necesitan y
/// <see cref="IUnidadDeTrabajo"/> para guardar. DependenciasUnitOfWorkTests lleva la lista de los que
/// todavía lo usan, y esa lista solo puede bajar.
/// </summary>
public interface IUnitOfWork : IUnidadDeTrabajo, IDisposable
{
    IUsuarioRepository Usuarios { get; }
    IRolRepository Roles { get; }
    IPrivilegioRepository Privilegios { get; }
    IUsuarioRolRepository UsuarioRoles { get; }
    IRolPrivilegioRepository RolPrivilegios { get; }
    ICorporativoRepository Corporativos { get; }
    IDivisionRepository Divisiones { get; }
    ICorporativoDivisionRepository CorporativoDivisiones { get; }
    IEmpresaRepository Empresas { get; }
    ICentroCostoRepository CentrosCosto { get; }
    IEmpleadoRepository Empleados { get; }
    ICarroRepository Carros { get; }
    ISolicitudReservaRepository SolicitudesReserva { get; }
    IViajeRepository Viajes { get; }
    IViajePausaRepository ViajePausas { get; }
    IPuntoRutaRepository PuntosRuta { get; }
    IRutaProcesadaRepository RutasProcesadas { get; }
    ICargaCombustibleRepository CargasCombustible { get; }
    ICambioEstatusCarroRepository CambiosEstatusCarro { get; }
    INotificacionRepository Notificaciones { get; }
    IOutboxMensajeRepository OutboxMensajes { get; }
    IDispositivoEmpleadoRepository Dispositivos { get; }

    /// <summary>Sesiones de los usuarios (refresh tokens).</summary>
    ISesionUsuarioRepository Sesiones { get; }
    IAuditoriaEventoRepository AuditoriaEventos { get; }
    IRevisionAuditoriaRepository RevisionesAuditoria { get; }
    IRevisionCombustibleRepository RevisionCombustible { get; }

    /// <summary>Lecturas para los reportes de la flota (PDF / Excel).</summary>
    IReporteFlotaRepository ReportesFlota { get; }
}
