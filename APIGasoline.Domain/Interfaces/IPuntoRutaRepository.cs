using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;

namespace APIGasoline.Domain.Interfaces;

public interface IPuntoRutaRepository
{
    Task<PuntoRuta?> GetByIdAsync(Guid puntoRutaId, CancellationToken cancellationToken = default);

    /// <summary>Puntos del viaje en orden de captura (para dibujar la ruta).</summary>
    Task<IReadOnlyList<PuntoRuta>> GetByViajeAsync(Guid viajeId, CancellationToken cancellationToken = default);

    /// <summary>Puntos de un viaje por páginas, en orden de captura (F011).</summary>
    Task<PaginaDe<PuntoRuta>> GetPaginaByViajeAsync(Guid viajeId, Paginacion pagina, CancellationToken cancellationToken = default);

    /// <summary>Timestamps ya registrados del viaje (para no duplicar al reintentar un lote).</summary>
    /// <summary>
    /// Momentos de captura ya guardados del viaje entre <paramref name="desde"/> y <paramref name="hasta"/>
    /// (incluidos). H-04: para deduplicar un lote basta con su rango, no con toda la ruta del viaje.
    /// </summary>
    Task<HashSet<DateTime>> GetTimestampsByViajeAsync(Guid viajeId, DateTime desde, DateTime hasta, CancellationToken cancellationToken = default);

    /// <summary>Cuántos puntos tiene el viaje (H-32: queda en el evento de auditoría al borrarlo).</summary>
    Task<int> ContarByViajeAsync(Guid viajeId, CancellationToken cancellationToken = default);

    Task AddRangeAsync(IEnumerable<PuntoRuta> puntos, CancellationToken cancellationToken = default);
    void Remove(PuntoRuta puntoRuta);
}
