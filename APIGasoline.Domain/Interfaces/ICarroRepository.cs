using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Domain.Interfaces;

public interface ICarroRepository
{
    Task<Carro?> GetByIdAsync(Guid carroId, CancellationToken cancellationToken = default);
    /// <summary>Varios carros por id (incluye los dados de baja).</summary>
    Task<IReadOnlyList<Carro>> GetByIdsAsync(IEnumerable<Guid> carroIds, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Carro>> GetAllAsync(Guid? empresaId = null, EstadoCarro? estado = null, CancellationToken cancellationToken = default);

    /// <summary>Lo mismo que <see cref="GetAllAsync"/>, paginado: solo la página pedida y el total (F011).</summary>
    Task<PaginaDe<Carro>> GetPaginaAsync(Paginacion pagina, Guid? empresaId = null, EstadoCarro? estado = null, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(Guid carroId, CancellationToken cancellationToken = default);
    /// <summary>Si ya hay un carro con esas placas en la empresa (las placas son únicas por empresa).</summary>
    /// <summary>Id del carro de la empresa con esas placas (sin contar <paramref name="excludeCarroId"/>), o null.</summary>
    Task<Guid?> GetIdPorPlacasAsync(Guid empresaId, string placas, Guid? excludeCarroId = null, CancellationToken cancellationToken = default);
    Task AddAsync(Carro carro, CancellationToken cancellationToken = default);
    void Remove(Carro carro);
}
