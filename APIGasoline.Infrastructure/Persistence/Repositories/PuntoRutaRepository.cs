using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace APIGasoline.Infrastructure.Persistence.Repositories;

internal sealed class PuntoRutaRepository : IPuntoRutaRepository
{
    private readonly AppDbContext _context;

    public PuntoRutaRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<PuntoRuta?> GetByIdAsync(Guid puntoRutaId, CancellationToken cancellationToken = default)
        => _context.PuntosRuta.FirstOrDefaultAsync(p => p.PuntoRutaId == puntoRutaId, cancellationToken);

    public async Task<IReadOnlyList<PuntoRuta>> GetByViajeAsync(Guid viajeId, CancellationToken cancellationToken = default)
        => await DelViaje(viajeId).ToListAsync(cancellationToken);

    public Task<PaginaDe<PuntoRuta>> GetPaginaByViajeAsync(Guid viajeId, Paginacion pagina, CancellationToken cancellationToken = default)
        => DelViaje(viajeId).APaginaAsync(pagina, cancellationToken);

    private IQueryable<PuntoRuta> DelViaje(Guid viajeId)
        => _context.PuntosRuta
            .AsNoTracking()
            .Where(p => p.ViajeId == viajeId)
            .OrderBy(p => p.TimestampCaptura)
            .ThenBy(p => p.PuntoRutaId);

    public async Task<HashSet<DateTime>> GetTimestampsByViajeAsync(Guid viajeId, DateTime desde, DateTime hasta, CancellationToken cancellationToken = default)
    {
        // Usa el índice único (viaje_id, timestamp_captura): lee solo el rango del lote
        var timestamps = await _context.PuntosRuta
            .AsNoTracking()
            .Where(p => p.ViajeId == viajeId && p.TimestampCaptura >= desde && p.TimestampCaptura <= hasta)
            .Select(p => p.TimestampCaptura)
            .ToListAsync(cancellationToken);

        return timestamps.ToHashSet();
    }

    public Task<int> ContarByViajeAsync(Guid viajeId, CancellationToken cancellationToken = default)
        => _context.PuntosRuta.CountAsync(p => p.ViajeId == viajeId, cancellationToken);

    public Task AddRangeAsync(IEnumerable<PuntoRuta> puntos, CancellationToken cancellationToken = default)
        => _context.PuntosRuta.AddRangeAsync(puntos, cancellationToken);

    public void Remove(PuntoRuta puntoRuta)
        => _context.PuntosRuta.Remove(puntoRuta);
}
