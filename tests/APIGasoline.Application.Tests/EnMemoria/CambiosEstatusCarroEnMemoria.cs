using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

internal sealed class CambiosEstatusCarroEnMemoria : ICambioEstatusCarroRepository
{
    public List<CambioEstatusCarro> Cambios { get; } = [];

    public Task<CambioEstatusCarro?> GetByIdAsync(Guid cambioEstatusCarroId, CancellationToken cancellationToken = default)
        => Task.FromResult(Cambios.FirstOrDefault(c => c.CambioEstatusCarroId == cambioEstatusCarroId));

    public Task<CambioEstatusCarro?> GetByIdParaActualizarAsync(Guid cambioEstatusCarroId, CancellationToken cancellationToken = default)
        => GetByIdAsync(cambioEstatusCarroId, cancellationToken);

    public Task<IReadOnlyList<CambioEstatusCarro>> GetAllAsync(
        Guid? empresaId = null,
        Guid? carroId = null,
        DateTime? desde = null,
        DateTime? hasta = null,
        CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(CambiosEstatusCarroEnMemoria), nameof(GetAllAsync));

    public Task<bool> ExistsByCarroAsync(Guid carroId, CancellationToken cancellationToken = default)
        => Task.FromResult(Cambios.Any(c => c.CarroId == carroId));

    public Task<bool> ExistsByViajeAsync(Guid viajeId, CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(CambiosEstatusCarroEnMemoria), nameof(ExistsByViajeAsync));

    public Task AddAsync(CambioEstatusCarro cambio, CancellationToken cancellationToken = default)
    {
        Cambios.Add(cambio);
        return Task.CompletedTask;
    }
}
