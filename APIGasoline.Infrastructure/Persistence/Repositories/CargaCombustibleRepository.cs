using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace APIGasoline.Infrastructure.Persistence.Repositories;

internal sealed class CargaCombustibleRepository : ICargaCombustibleRepository
{
    private readonly AppDbContext _context;

    public CargaCombustibleRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<CargaCombustible?> GetByIdAsync(Guid cargaCombustibleId, CancellationToken cancellationToken = default)
        => _context.CargasCombustible.FirstOrDefaultAsync(c => c.CargaCombustibleId == cargaCombustibleId, cancellationToken);

    public async Task<IReadOnlyList<CargaCombustible>> GetAllAsync(Guid? empresaId = null, Guid? viajeId = null, DateTime? desde = null, DateTime? hasta = null, CancellationToken cancellationToken = default)
        => await Consultar(empresaId, viajeId, desde, hasta).ToListAsync(cancellationToken);

    /// <summary>F011: como <see cref="GetAllAsync"/>, pero solo una página (y el total).</summary>
    public Task<PaginaDe<CargaCombustible>> GetPaginaAsync(Paginacion pagina, Guid? empresaId = null, Guid? viajeId = null, DateTime? desde = null, DateTime? hasta = null, CancellationToken cancellationToken = default)
        => Consultar(empresaId, viajeId, desde, hasta).APaginaAsync(pagina, cancellationToken);

    private IQueryable<CargaCombustible> Consultar(Guid? empresaId, Guid? viajeId, DateTime? desde, DateTime? hasta)
    {
        var query = _context.CargasCombustible.AsNoTracking();

        if (empresaId is not null)
            query = query.Where(c => c.EmpresaId == empresaId);

        if (viajeId is not null)
            query = query.Where(c => c.ViajeId == viajeId);

        if (desde is not null)
            query = query.Where(c => c.FechaCarga >= desde);

        if (hasta is not null)
            query = query.Where(c => c.FechaCarga <= hasta);

        return query
            .OrderByDescending(c => c.FechaCarga)
            .ThenByDescending(c => c.CargaCombustibleId);
    }

    public Task<bool> ExisteEnFechaAsync(Guid viajeId, DateTime fechaCarga, Guid? excludeCargaCombustibleId = null, CancellationToken cancellationToken = default)
        => _context.CargasCombustible.AnyAsync(
            c => c.ViajeId == viajeId
                 && c.FechaCarga == fechaCarga
                 && (excludeCargaCombustibleId == null || c.CargaCombustibleId != excludeCargaCombustibleId),
            cancellationToken);

    public async Task<IReadOnlyList<CargaCombustible>> GetSinUbicacionByViajeAsync(Guid viajeId, CancellationToken cancellationToken = default)
        => await _context.CargasCombustible
            .Where(c => c.ViajeId == viajeId && (c.UbicacionLat == null || c.UbicacionLng == null))
            .OrderBy(c => c.FechaCarga)
            .ToListAsync(cancellationToken);

    public Task<bool> ExistsByViajeAsync(Guid viajeId, CancellationToken cancellationToken = default)
        => _context.CargasCombustible.AnyAsync(c => c.ViajeId == viajeId, cancellationToken);

    public Task<bool> ExistsByCentroCostoAsync(Guid centroCostoId, CancellationToken cancellationToken = default)
        => _context.CargasCombustible.AnyAsync(c => c.CentroCostoId == centroCostoId, cancellationToken);

    public async Task<decimal> SumLitrosByViajeAsync(Guid viajeId, CancellationToken cancellationToken = default)
        => await _context.CargasCombustible
            .Where(c => c.ViajeId == viajeId)
            .SumAsync(c => (decimal?)c.Litros, cancellationToken) ?? 0m;

    public async Task AddAsync(CargaCombustible cargaCombustible, CancellationToken cancellationToken = default)
        => await _context.CargasCombustible.AddAsync(cargaCombustible, cancellationToken);

    public void Remove(CargaCombustible cargaCombustible)
        => _context.CargasCombustible.Remove(cargaCombustible);
}
