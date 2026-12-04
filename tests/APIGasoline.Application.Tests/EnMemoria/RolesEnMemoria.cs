using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

/// <summary>Roles. <see cref="ActivosPorUsuario"/> dice qué roles activos tiene cada usuario.</summary>
internal sealed class RolesEnMemoria : IRolRepository
{
    public List<Rol> Roles { get; } = [];

    public Dictionary<Guid, List<Rol>> ActivosPorUsuario { get; } = [];

    public Task<Rol?> GetByIdAsync(Guid rolId, CancellationToken cancellationToken = default)
        => Task.FromResult(Roles.FirstOrDefault(r => r.RolId == rolId));

    public Task<IReadOnlyList<Rol>> GetAllAsync(Guid? empresaId = null, bool soloGlobales = false, CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(RolesEnMemoria), nameof(GetAllAsync));

    public Task<IReadOnlyList<Rol>> GetActivosByUsuarioAsync(Guid usuarioId, Guid? empresaId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Rol>>(ActivosPorUsuario.GetValueOrDefault(usuarioId) ?? []);

    public Task<bool> ExistsAsync(Guid rolId, CancellationToken cancellationToken = default)
        => Task.FromResult(Roles.Any(r => r.RolId == rolId));

    public Task<Rol?> GetByNombreAsync(string nombre, Guid? empresaId, CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(RolesEnMemoria), nameof(GetByNombreAsync));

    public Task<bool> NombreExistsAsync(string nombre, Guid? empresaId, Guid? excludeRolId = null, CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(RolesEnMemoria), nameof(NombreExistsAsync));

    public Task AddAsync(Rol rol, CancellationToken cancellationToken = default)
    {
        Roles.Add(rol);
        return Task.CompletedTask;
    }

    public void Remove(Rol rol) => Roles.Remove(rol);
}
