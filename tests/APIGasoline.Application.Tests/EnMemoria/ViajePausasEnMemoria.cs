using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

internal sealed class ViajePausasEnMemoria : IViajePausaRepository
{
    public List<ViajePausa> Pausas { get; } = [];

    public Task<ViajePausa?> GetUltimaByViajeAsync(Guid viajeId, CancellationToken cancellationToken = default)
        => Task.FromResult(Pausas
            .Where(p => p.ViajeId == viajeId)
            .OrderByDescending(p => p.FechaInicio)
            .ThenByDescending(p => p.ViajePausaId)
            .FirstOrDefault());

    public Task<ViajePausa?> GetAbiertaByViajeAsync(Guid viajeId, CancellationToken cancellationToken = default)
        => Task.FromResult(Pausas
            .Where(p => p.ViajeId == viajeId && p.EstaAbierta)
            .OrderByDescending(p => p.FechaInicio)
            .FirstOrDefault());

    public Task<IReadOnlyList<ViajePausa>> GetByViajesAsync(IReadOnlyCollection<Guid> viajeIds, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ViajePausa>>(Pausas
            .Where(p => viajeIds.Contains(p.ViajeId))
            .OrderBy(p => p.FechaInicio)
            .ToList());

    public Task AddAsync(ViajePausa pausa, CancellationToken cancellationToken = default)
    {
        Pausas.Add(pausa);
        return Task.CompletedTask;
    }

    public Task AddRangeAsync(IEnumerable<ViajePausa> pausas, CancellationToken cancellationToken = default)
    {
        Pausas.AddRange(pausas);
        return Task.CompletedTask;
    }
}
