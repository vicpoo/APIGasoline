using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

/// <summary>Privilegios activos por rol y efectivos por usuario (para el techo de privilegios).</summary>
internal sealed class PrivilegiosEnMemoria : IPrivilegioRepository
{
    /// <summary>Privilegios activos de cada rol.</summary>
    public Dictionary<Guid, string[]> ClavesPorRol { get; } = [];

    /// <summary>Privilegios efectivos de cada usuario (A008). Sin entrada: ninguno.</summary>
    public Dictionary<Guid, string[]> ClavesPorUsuario { get; } = [];

    public Task<Privilegio?> GetByIdAsync(Guid privilegioId, CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(PrivilegiosEnMemoria), nameof(GetByIdAsync));

    public Task<IReadOnlyList<Privilegio>> GetAllAsync(string? modulo = null, CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(PrivilegiosEnMemoria), nameof(GetAllAsync));

    public Task<bool> ExistsAsync(Guid privilegioId, CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(PrivilegiosEnMemoria), nameof(ExistsAsync));

    public Task<bool> ClaveExistsAsync(string clave, CancellationToken cancellationToken = default)
        => Task.FromResult(ClavesPorRol.Values.Any(claves => claves.Contains(clave)));

    public Task<IReadOnlyList<string>> GetClavesActivasByRolesAsync(IReadOnlyList<Guid> rolIds, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>(rolIds
            .SelectMany(id => ClavesPorRol.GetValueOrDefault(id) ?? [])
            .Distinct()
            .ToList());

    public Task<IReadOnlyList<string>> GetClavesEfectivasAsync(Guid usuarioId, Guid? empresaId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>(ClavesPorUsuario.GetValueOrDefault(usuarioId) ?? []);

    public Task AddAsync(Privilegio privilegio, CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(PrivilegiosEnMemoria), nameof(AddAsync));

    public void Remove(Privilegio privilegio)
        => throw NoImplementado.En(nameof(PrivilegiosEnMemoria), nameof(Remove));
}
