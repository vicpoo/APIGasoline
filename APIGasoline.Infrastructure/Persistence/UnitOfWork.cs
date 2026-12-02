using APIGasoline.Domain.Exceptions;
using APIGasoline.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using APIGasoline.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore.Storage;

namespace APIGasoline.Infrastructure.Persistence;

internal sealed class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    private IDbContextTransaction? _transaction;

    public UnitOfWork(AppDbContext context)
    {
        _context = context;
        Usuarios = new UsuarioRepository(context);
        Roles = new RolRepository(context);
        Privilegios = new PrivilegioRepository(context);
        UsuarioRoles = new UsuarioRolRepository(context);
        RolPrivilegios = new RolPrivilegioRepository(context);
        Corporativos = new CorporativoRepository(context);
        Divisiones = new DivisionRepository(context);
        CorporativoDivisiones = new CorporativoDivisionRepository(context);
        Empresas = new EmpresaRepository(context);
        CentrosCosto = new CentroCostoRepository(context);
        Empleados = new EmpleadoRepository(context);
        Carros = new CarroRepository(context);
        SolicitudesReserva = new SolicitudReservaRepository(context);
        Viajes = new ViajeRepository(context);
        ViajePausas = new ViajePausaRepository(context);
        PuntosRuta = new PuntoRutaRepository(context);
        RutasProcesadas = new RutaProcesadaRepository(context);
        CargasCombustible = new CargaCombustibleRepository(context);
        CambiosEstatusCarro = new CambioEstatusCarroRepository(context);
        Notificaciones = new NotificacionRepository(context);
        OutboxMensajes = new OutboxMensajeRepository(context);
        Dispositivos = new DispositivoEmpleadoRepository(context);
        Sesiones = new SesionUsuarioRepository(context);
        AuditoriaEventos = new AuditoriaEventoRepository(context);
        RevisionesAuditoria = new RevisionAuditoriaRepository(context);
        RevisionCombustible = new RevisionCombustibleRepository(context);
        ReportesFlota = new ReporteFlotaRepository(context);
    }

    public IUsuarioRepository Usuarios { get; }
    public IRolRepository Roles { get; }
    public IPrivilegioRepository Privilegios { get; }
    public IUsuarioRolRepository UsuarioRoles { get; }
    public IRolPrivilegioRepository RolPrivilegios { get; }
    public ICorporativoRepository Corporativos { get; }
    public IDivisionRepository Divisiones { get; }
    public ICorporativoDivisionRepository CorporativoDivisiones { get; }
    public IEmpresaRepository Empresas { get; }
    public ICentroCostoRepository CentrosCosto { get; }
    public IEmpleadoRepository Empleados { get; }
    public ICarroRepository Carros { get; }
    public ISolicitudReservaRepository SolicitudesReserva { get; }
    public IViajeRepository Viajes { get; }
    public IViajePausaRepository ViajePausas { get; }
    public IPuntoRutaRepository PuntosRuta { get; }
    public IRutaProcesadaRepository RutasProcesadas { get; }
    public ICargaCombustibleRepository CargasCombustible { get; }
    public ICambioEstatusCarroRepository CambiosEstatusCarro { get; }
    public INotificacionRepository Notificaciones { get; }
    public IOutboxMensajeRepository OutboxMensajes { get; }
    public IDispositivoEmpleadoRepository Dispositivos { get; }
    public ISesionUsuarioRepository Sesiones { get; }
    public IAuditoriaEventoRepository AuditoriaEventos { get; }
    public IRevisionAuditoriaRepository RevisionesAuditoria { get; }
    public IRevisionCombustibleRepository RevisionCombustible { get; }
    public IReporteFlotaRepository ReportesFlota { get; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        => GuardarAsync(cancellationToken);

    public async Task<bool> SaveChangesSalvoConcurrenciaAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await GuardarAsync(cancellationToken);
            return true;
        }
        // Con una transacción manual abierta, un interbloqueo la deshace completa: no se puede
        // reintentar solo este SaveChanges, así que ese caso se lanza (lo traduce el middleware)
        catch (DbUpdateException ex) when (ViolacionUnicidad.EsDuplicado(ex, out _) || (_transaction is null && Interbloqueo.Es(ex)))
        {
            _context.ChangeTracker.Clear();
            return false;
        }
        // Según dónde ocurra, el interbloqueo puede llegar como SqlException sin envolver
        catch (Exception ex) when (_transaction is null && Interbloqueo.Es(ex))
        {
            _context.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task EjecutarEnTransaccionAsync(Func<CancellationToken, Task> operacion, CancellationToken cancellationToken = default)
    {
        // Ya hay una abierta (la de un handler que llama a otro paso transaccional): se suma a ella
        if (_transaction is not null)
        {
            await operacion(cancellationToken);
            return;
        }

        await BeginTransactionAsync(cancellationToken);

        try
        {
            await operacion(cancellationToken);
        }
        catch
        {
            // CancellationToken.None: se deshace aunque el cliente haya cancelado
            await RollbackTransactionAsync(CancellationToken.None);
            throw;
        }

        // Si el guardado o el commit fallan, CommitTransactionAsync ya deshace la transacción
        await CommitTransactionAsync(cancellationToken);
    }

    private async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        _transaction ??= await _context.Database.BeginTransactionAsync(cancellationToken);
    }

    private async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction is null) return;

        try
        {
            await GuardarAsync(cancellationToken);
            await _transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await RollbackTransactionAsync(cancellationToken);
            throw;
        }
        finally
        {
            await DisposeTransactionAsync();
        }
    }

    private async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction is null) return;

        await _transaction.RollbackAsync(cancellationToken);
        await DisposeTransactionAsync();
    }

    /// <summary>
    /// H-14: un conflicto de concurrencia (concurrency token o rowversion) sale como
    /// <see cref="ConflictoDeConcurrenciaException"/>, que Application puede atrapar sin depender de EF.
    /// Los cambios pendientes se descartan para que el handler pueda volver a leer el estado actual.
    /// </summary>
    private async Task<int> GuardarAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _context.ChangeTracker.Clear();
            throw new ConflictoDeConcurrenciaException(ex);
        }
    }

    private async Task DisposeTransactionAsync()
    {
        if (_transaction is not null)
        {
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public void Dispose()
    {
        _transaction?.Dispose();
    }
}