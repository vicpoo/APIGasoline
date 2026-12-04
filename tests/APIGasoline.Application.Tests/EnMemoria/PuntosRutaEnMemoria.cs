using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

internal sealed class PuntosRutaEnMemoria : IPuntoRutaRepository
{
    public List<PuntoRuta> Puntos { get; } = [];

    public Task<int> ContarByViajeAsync(Guid viajeId, CancellationToken cancellationToken = default)
        => Task.FromResult(Puntos.Count(p => p.ViajeId == viajeId));

    public Task<PuntoRuta?> GetByIdAsync(Guid puntoRutaId, CancellationToken cancellationToken = default)
        => Task.FromResult(Puntos.FirstOrDefault(p => p.PuntoRutaId == puntoRutaId));

    public Task<IReadOnlyList<PuntoRuta>> GetByViajeAsync(Guid viajeId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<PuntoRuta>>(Puntos.Where(p => p.ViajeId == viajeId).OrderBy(p => p.TimestampCaptura).ToList());

    public Task<PaginaDe<PuntoRuta>> GetPaginaByViajeAsync(Guid viajeId, Paginacion pagina, CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(PuntosRutaEnMemoria), nameof(GetPaginaByViajeAsync));

    /// <summary>Rangos consultados (para revisar que no se lea toda la ruta).</summary>
    public List<(DateTime Desde, DateTime Hasta)> RangosLeidos { get; } = [];

    public Task<HashSet<DateTime>> GetTimestampsByViajeAsync(Guid viajeId, DateTime desde, DateTime hasta, CancellationToken cancellationToken = default)
    {
        RangosLeidos.Add((desde, hasta));
        return Task.FromResult(Puntos
            .Where(p => p.ViajeId == viajeId && p.TimestampCaptura >= desde && p.TimestampCaptura <= hasta)
            .Select(p => p.TimestampCaptura)
            .ToHashSet());
    }

    public Task AddRangeAsync(IEnumerable<PuntoRuta> puntos, CancellationToken cancellationToken = default)
    {
        Puntos.AddRange(puntos);
        return Task.CompletedTask;
    }

    public void Remove(PuntoRuta puntoRuta) => Puntos.Remove(puntoRuta);
}
