using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

internal sealed class EmpleadosEnMemoria : IEmpleadoRepository
{
    public List<Empleado> Empleados { get; } = [];

    public Task<Empleado?> GetByIdAsync(Guid empleadoId, CancellationToken cancellationToken = default)
        => Task.FromResult(Empleados.FirstOrDefault(e => e.EmpleadoId == empleadoId));

    public Task<IReadOnlyList<Empleado>> GetByIdsAsync(IEnumerable<Guid> empleadoIds, CancellationToken cancellationToken = default)
    {
        var ids = empleadoIds.ToHashSet();
        return Task.FromResult<IReadOnlyList<Empleado>>(Empleados.Where(e => ids.Contains(e.EmpleadoId)).ToList());
    }

    public Task<Empleado?> GetByUsuarioIdAsync(Guid usuarioId, CancellationToken cancellationToken = default)
        => Task.FromResult(Empleados.FirstOrDefault(e => e.UsuarioId == usuarioId));

    public Task<IReadOnlyList<Empleado>> GetAllAsync(Guid? empresaId = null, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Empleado>>(Empleados.Where(e => empresaId is null || e.EmpresaId == empresaId).ToList());

    public Task<PaginaDe<Empleado>> GetPaginaAsync(Paginacion pagina, Guid? empresaId = null, CancellationToken cancellationToken = default)
        => Task.FromResult(PaginaEnMemoria.De(Empleados.Where(e => empresaId is null || e.EmpresaId == empresaId).OrderBy(e => e.EmpleadoId), pagina));

    public Task<bool> ExistsAsync(Guid empleadoId, CancellationToken cancellationToken = default)
        => Task.FromResult(Empleados.Any(e => e.EmpleadoId == empleadoId));

    public Task<bool> UsuarioAsignadoAsync(Guid usuarioId, Guid? excludeEmpleadoId = null, CancellationToken cancellationToken = default)
        => Task.FromResult(Empleados.Any(e => e.UsuarioId == usuarioId && e.EmpleadoId != excludeEmpleadoId));

    /// <summary>Empleados que tienen cada privilegio (por clave). Sin entrada: ninguno.</summary>
    public Dictionary<string, List<Guid>> ConPrivilegio { get; } = [];

    public Task<IReadOnlyList<Guid>> GetIdsConPrivilegioAsync(Guid empresaId, string clavePrivilegio, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Guid>>(ConPrivilegio.GetValueOrDefault(clavePrivilegio)?
            .Where(id => Empleados.Any(e => e.EmpleadoId == id && e.EmpresaId == empresaId))
            .ToList() ?? []);

    public Task AddAsync(Empleado empleado, CancellationToken cancellationToken = default)
    {
        Empleados.Add(empleado);
        return Task.CompletedTask;
    }
}
