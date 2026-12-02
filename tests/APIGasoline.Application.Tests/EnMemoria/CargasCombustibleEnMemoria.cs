using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

internal sealed class CargasCombustibleEnMemoria : ICargaCombustibleRepository
{
    public List<CargaCombustible> Cargas { get; } = [];

    public Task<CargaCombustible?> GetByIdAsync(Guid cargaCombustibleId, CancellationToken cancellationToken = default)
        => Task.FromResult(Cargas.FirstOrDefault(c => c.CargaCombustibleId == cargaCombustibleId));

    public Task<IReadOnlyList<CargaCombustible>> GetAllAsync(
        Guid? empresaId = null,
        Guid? viajeId = null,
        DateTime? desde = null,
        DateTime? hasta = null,
        CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(CargasCombustibleEnMemoria), nameof(GetAllAsync));

    public Task<PaginaDe<CargaCombustible>> GetPaginaAsync(Paginacion pagina, Guid? empresaId = null, Guid? viajeId = null, DateTime? desde = null, DateTime? hasta = null, CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(CargasCombustibleEnMemoria), nameof(GetPaginaAsync));

    public Task<bool> ExisteEnFechaAsync(Guid viajeId, DateTime fechaCarga, Guid? excludeCargaCombustibleId = null, CancellationToken cancellationToken = default)
        => Task.FromResult(Cargas.Any(c => c.ViajeId == viajeId && c.FechaCarga == fechaCarga && c.CargaCombustibleId != excludeCargaCombustibleId));

    public Task<IReadOnlyList<CargaCombustible>> GetSinUbicacionByViajeAsync(Guid viajeId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<CargaCombustible>>(Cargas.Where(c => c.ViajeId == viajeId && c.UbicacionLat is null).ToList());

    public Task<bool> ExistsByViajeAsync(Guid viajeId, CancellationToken cancellationToken = default)
        => Task.FromResult(Cargas.Any(c => c.ViajeId == viajeId));

    public Task<bool> ExistsByCentroCostoAsync(Guid centroCostoId, CancellationToken cancellationToken = default)
        => Task.FromResult(Cargas.Any(c => c.CentroCostoId == centroCostoId));

    public Task<decimal> SumLitrosByViajeAsync(Guid viajeId, CancellationToken cancellationToken = default)
        => Task.FromResult(Cargas.Where(c => c.ViajeId == viajeId).Sum(c => c.Litros));

    public Task AddAsync(CargaCombustible cargaCombustible, CancellationToken cancellationToken = default)
    {
        Cargas.Add(cargaCombustible);
        return Task.CompletedTask;
    }

    public void Remove(CargaCombustible cargaCombustible) => Cargas.Remove(cargaCombustible);
}
