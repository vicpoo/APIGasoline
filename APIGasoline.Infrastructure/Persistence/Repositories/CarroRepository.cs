using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace APIGasoline.Infrastructure.Persistence.Repositories;

internal sealed class CarroRepository : ICarroRepository
{
    private readonly AppDbContext _context;

    public CarroRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<Carro?> GetByIdAsync(Guid carroId, CancellationToken cancellationToken = default)
        => _context.Carros.FirstOrDefaultAsync(c => c.CarroId == carroId, cancellationToken);

    public async Task<IReadOnlyList<Carro>> GetByIdsAsync(IEnumerable<Guid> carroIds, CancellationToken cancellationToken = default)
    {
        var ids = carroIds.Distinct().ToList();

        if (ids.Count == 0)
            return [];

        return await _context.Carros
            .AsNoTracking()
            .Where(c => ids.Contains(c.CarroId))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Carro>> GetAllAsync(Guid? empresaId = null, EstadoCarro? estado = null, CancellationToken cancellationToken = default)
        => await Consultar(empresaId, estado).ToListAsync(cancellationToken);

    /// <summary>F011: como <see cref="GetAllAsync"/>, pero solo una página (y el total).</summary>
    public Task<PaginaDe<Carro>> GetPaginaAsync(Paginacion pagina, Guid? empresaId = null, EstadoCarro? estado = null, CancellationToken cancellationToken = default)
        => Consultar(empresaId, estado).APaginaAsync(pagina, cancellationToken);

    private IQueryable<Carro> Consultar(Guid? empresaId, EstadoCarro? estado)
    {
        var query = _context.Carros.AsNoTracking();

        if (empresaId is not null)
            query = query.Where(c => c.EmpresaId == empresaId);

        if (estado is not null)
            query = query.Where(c => c.Estado == estado);

        return query
            .OrderBy(c => c.CarroId);
    }

    public Task<bool> ExistsAsync(Guid carroId, CancellationToken cancellationToken = default)
        => _context.Carros.AnyAsync(c => c.CarroId == carroId, cancellationToken);

    // A006: las placas son únicas dentro de cada empresa (índice único empresa_id + placas)
    public Task<Guid?> GetIdPorPlacasAsync(Guid empresaId, string placas, Guid? excludeCarroId = null, CancellationToken cancellationToken = default)
        => _context.Carros
            .Where(c => c.EmpresaId == empresaId && c.Placas == placas && (excludeCarroId == null || c.CarroId != excludeCarroId))
            .Select(c => (Guid?)c.CarroId)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task AddAsync(Carro carro, CancellationToken cancellationToken = default)
        => await _context.Carros.AddAsync(carro, cancellationToken);

    public void Remove(Carro carro)
        => _context.Carros.Remove(carro);
}
