using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

internal sealed class CarrosEnMemoria : ICarroRepository
{
    public List<Carro> Carros { get; } = [];

    public Task<Carro?> GetByIdAsync(Guid carroId, CancellationToken cancellationToken = default)
        => Task.FromResult(Carros.FirstOrDefault(c => c.CarroId == carroId));

    public Task<IReadOnlyList<Carro>> GetByIdsAsync(IEnumerable<Guid> carroIds, CancellationToken cancellationToken = default)
    {
        var ids = carroIds.ToHashSet();
        return Task.FromResult<IReadOnlyList<Carro>>(Carros.Where(c => ids.Contains(c.CarroId)).ToList());
    }

    public Task<IReadOnlyList<Carro>> GetAllAsync(Guid? empresaId = null, EstadoCarro? estado = null, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Carro>>(Carros
            .Where(c => empresaId is null || c.EmpresaId == empresaId)
            .Where(c => estado is null || c.Estado == estado)
            .ToList());

    public Task<PaginaDe<Carro>> GetPaginaAsync(Paginacion pagina, Guid? empresaId = null, EstadoCarro? estado = null, CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(CarrosEnMemoria), nameof(GetPaginaAsync));

    public Task<bool> ExistsAsync(Guid carroId, CancellationToken cancellationToken = default)
        => Task.FromResult(Carros.Any(c => c.CarroId == carroId));

    public Task<Guid?> GetIdPorPlacasAsync(Guid empresaId, string placas, Guid? excludeCarroId = null, CancellationToken cancellationToken = default)
        => Task.FromResult(Carros
            .Where(c => c.EmpresaId == empresaId && c.CarroId != excludeCarroId && string.Equals(c.Placas, placas, StringComparison.OrdinalIgnoreCase))
            .Select(c => (Guid?)c.CarroId)
            .FirstOrDefault());

    public Task AddAsync(Carro carro, CancellationToken cancellationToken = default)
    {
        Carros.Add(carro);
        return Task.CompletedTask;
    }

    public void Remove(Carro carro) => Carros.Remove(carro);
}
