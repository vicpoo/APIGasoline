using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

/// <summary>
/// <see cref="IUnitOfWork"/> en memoria y tipado, para probar handlers sin base de datos (H-12).
/// - Los repositorios que ya tienen versión en memoria están listos (Sesiones, Usuarios, Empleados,
///   Roles, Privilegios, Viajes, ViajePausas, Carros, SolicitudesReserva, CambiosEstatusCarro, Empresas,
///   PuntosRuta, OutboxMensajes, Notificaciones, CargasCombustible).
/// - Los demás se asignan en la prueba con una implementación propia; si un handler usa uno que la
///   prueba no asignó, falla con un mensaje que dice cuál falta.
/// Al ser una clase normal (no un proxy), renombrar o cambiar un método de un repositorio rompe la
/// compilación de las pruebas en lugar de fallar en ejecución.
/// </summary>
internal sealed class UnidadDeTrabajoEnMemoria : IUnitOfWork
{
    public SesionesEnMemoria Sesiones { get; } = new();
    public UsuariosEnMemoria Usuarios { get; } = new();
    public EmpleadosEnMemoria Empleados { get; } = new();
    public RolesEnMemoria Roles { get; } = new();
    public PrivilegiosEnMemoria Privilegios { get; } = new();
    public ViajesEnMemoria Viajes { get; } = new();
    public ViajePausasEnMemoria ViajePausas { get; } = new();
    public CarrosEnMemoria Carros { get; } = new();
    public SolicitudesReservaEnMemoria SolicitudesReserva { get; } = new();
    public CambiosEstatusCarroEnMemoria CambiosEstatusCarro { get; } = new();
    public EmpresasEnMemoria Empresas { get; } = new();
    public PuntosRutaEnMemoria PuntosRuta { get; } = new();
    public OutboxMensajesEnMemoria OutboxMensajes { get; } = new();
    public NotificacionesEnMemoria Notificaciones { get; } = new();
    public CargasCombustibleEnMemoria CargasCombustible { get; } = new();

    public IUsuarioRolRepository? UsuarioRoles { get; set; }
    public IRolPrivilegioRepository? RolPrivilegios { get; set; }
    public ICorporativoRepository? Corporativos { get; set; }
    public IDivisionRepository? Divisiones { get; set; }
    public ICorporativoDivisionRepository? CorporativoDivisiones { get; set; }
    public ICentroCostoRepository? CentrosCosto { get; set; }
    public IRutaProcesadaRepository? RutasProcesadas { get; set; }
    public IDispositivoEmpleadoRepository? Dispositivos { get; set; }
    public IAuditoriaEventoRepository? AuditoriaEventos { get; set; }
    public IRevisionAuditoriaRepository? RevisionesAuditoria { get; set; }
    public IRevisionCombustibleRepository? RevisionCombustible { get; set; }
    public IReporteFlotaRepository? ReportesFlota { get; set; }

    /// <summary>Veces que se guardó con éxito (SaveChanges o SaveChangesSalvoConcurrencia).</summary>
    public int Guardados { get; private set; }

    /// <summary>Si se asigna, el siguiente SaveChangesAsync lanza esta excepción (una sola vez).</summary>
    public Exception? FallarAlGuardar { get; set; }

    /// <summary>
    /// Se ejecuta justo antes de lanzar <see cref="FallarAlGuardar"/>. Simula lo que hace la unidad de trabajo
    /// real al chocar: descartar los cambios y dejar visible lo que guardó la otra petición.
    /// </summary>
    public Action? AlFallarAlGuardar { get; set; }

    /// <summary>
    /// Si es true, el siguiente SaveChangesSalvoConcurrenciaAsync devuelve false (una sola vez), como
    /// cuando otra petición simultánea ganó el índice único o hubo un interbloqueo.
    /// </summary>
    public bool ChocarAlGuardar { get; set; }

    /// <summary>
    /// Se ejecuta al chocar. Simula que la unidad de trabajo real descarta los cambios pendientes (por ejemplo,
    /// quitar de los repositorios lo que se agregó en ese intento).
    /// </summary>
    public Action? AlChocar { get; set; }

    public bool TransaccionAbierta { get; private set; }

    IUsuarioRepository IUnitOfWork.Usuarios => Usuarios;
    IRolRepository IUnitOfWork.Roles => Roles;
    IPrivilegioRepository IUnitOfWork.Privilegios => Privilegios;
    IUsuarioRolRepository IUnitOfWork.UsuarioRoles => Requerido(UsuarioRoles);
    IRolPrivilegioRepository IUnitOfWork.RolPrivilegios => Requerido(RolPrivilegios);
    ICorporativoRepository IUnitOfWork.Corporativos => Requerido(Corporativos);
    IDivisionRepository IUnitOfWork.Divisiones => Requerido(Divisiones);
    ICorporativoDivisionRepository IUnitOfWork.CorporativoDivisiones => Requerido(CorporativoDivisiones);
    IEmpresaRepository IUnitOfWork.Empresas => Empresas;
    ICentroCostoRepository IUnitOfWork.CentrosCosto => Requerido(CentrosCosto);
    IEmpleadoRepository IUnitOfWork.Empleados => Empleados;
    ICarroRepository IUnitOfWork.Carros => Carros;
    ISolicitudReservaRepository IUnitOfWork.SolicitudesReserva => SolicitudesReserva;
    IViajeRepository IUnitOfWork.Viajes => Viajes;
    IViajePausaRepository IUnitOfWork.ViajePausas => ViajePausas;
    IPuntoRutaRepository IUnitOfWork.PuntosRuta => PuntosRuta;
    IRutaProcesadaRepository IUnitOfWork.RutasProcesadas => Requerido(RutasProcesadas);
    ICargaCombustibleRepository IUnitOfWork.CargasCombustible => CargasCombustible;
    ICambioEstatusCarroRepository IUnitOfWork.CambiosEstatusCarro => CambiosEstatusCarro;
    INotificacionRepository IUnitOfWork.Notificaciones => Notificaciones;
    IOutboxMensajeRepository IUnitOfWork.OutboxMensajes => OutboxMensajes;
    IDispositivoEmpleadoRepository IUnitOfWork.Dispositivos => Requerido(Dispositivos);
    ISesionUsuarioRepository IUnitOfWork.Sesiones => Sesiones;
    IAuditoriaEventoRepository IUnitOfWork.AuditoriaEventos => Requerido(AuditoriaEventos);
    IRevisionAuditoriaRepository IUnitOfWork.RevisionesAuditoria => Requerido(RevisionesAuditoria);
    IRevisionCombustibleRepository IUnitOfWork.RevisionCombustible => Requerido(RevisionCombustible);
    IReporteFlotaRepository IUnitOfWork.ReportesFlota => Requerido(ReportesFlota);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (FallarAlGuardar is { } ex)
        {
            FallarAlGuardar = null;

            var alFallar = AlFallarAlGuardar;
            AlFallarAlGuardar = null;
            alFallar?.Invoke();
            return Task.FromException<int>(ex);
        }

        Guardados++;
        return Task.FromResult(1);
    }

    public Task<bool> SaveChangesSalvoConcurrenciaAsync(CancellationToken cancellationToken = default)
    {
        if (ChocarAlGuardar)
        {
            ChocarAlGuardar = false;

            // Se limpia antes de llamarlo: el callback puede programar otro choque
            var alChocar = AlChocar;
            AlChocar = null;
            alChocar?.Invoke();
            return Task.FromResult(false);
        }

        Guardados++;
        return Task.FromResult(true);
    }

    /// <summary>Transacciones confirmadas y deshechas con EjecutarEnTransaccionAsync.</summary>
    public int Confirmadas { get; private set; }

    public int Deshechas { get; private set; }

    public async Task EjecutarEnTransaccionAsync(Func<CancellationToken, Task> operacion, CancellationToken cancellationToken = default)
    {
        if (TransaccionAbierta)
        {
            await operacion(cancellationToken);
            return;
        }

        TransaccionAbierta = true;

        try
        {
            await operacion(cancellationToken);
            await SaveChangesAsync(cancellationToken);
        }
        catch
        {
            TransaccionAbierta = false;
            Deshechas++;
            throw;
        }

        TransaccionAbierta = false;
        Confirmadas++;
    }

    public void Dispose()
    {
    }

    private static T Requerido<T>(T? repositorio) where T : class
        => repositorio ?? throw new InvalidOperationException(
            $"La prueba no asignó {typeof(T).Name} en {nameof(UnidadDeTrabajoEnMemoria)}.");
}

/// <summary>Para los métodos que una versión en memoria no implementa (todavía ninguna prueba los usa).</summary>
internal static class NoImplementado
{
    public static NotSupportedException En(string repositorio, string metodo)
        => new($"{repositorio}.{metodo} no está implementado en memoria. Impleméntalo si una prueba lo necesita.");
}
