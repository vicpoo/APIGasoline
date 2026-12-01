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

    public Task<bool> ExistsAsync(Guid empleadoId, CancellationToken cancellationToken = default)
        => Task.FromResult(Empleados.Any(e => e.EmpleadoId == empleadoId));

    public Task<bool> UsuarioAsignadoAsync(Guid usuarioId, Guid? excludeEmpleadoId = null, CancellationToken cancellationToken = default)
        => Task.FromResult(Empleados.Any(e => e.UsuarioId == usuarioId && e.EmpleadoId != excludeEmpleadoId));

    public Task<IReadOnlyList<Guid>> GetIdsConPrivilegioAsync(Guid empresaId, string clavePrivilegio, CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(EmpleadosEnMemoria), nameof(GetIdsConPrivilegioAsync));

    public Task AddAsync(Empleado empleado, CancellationToken cancellationToken = default)
    {
        Empleados.Add(empleado);
        return Task.CompletedTask;
    }
}
