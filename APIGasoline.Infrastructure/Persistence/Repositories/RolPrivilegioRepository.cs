using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace APIGasoline.Infrastructure.Persistence.Repositories;

internal sealed class RolPrivilegioRepository : IRolPrivilegioRepository
{
    private readonly AppDbContext _context;

    public RolPrivilegioRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<RolPrivilegio?> GetByIdAsync(Guid rolPrivilegioId, CancellationToken cancellationToken = default)
        => _context.RolPrivilegios.FirstOrDefaultAsync(rp => rp.RolPrivilegioId == rolPrivilegioId, cancellationToken);

    public async Task<IReadOnlyList<RolPrivilegio>> GetAllAsync(Guid? rolId = null, Guid? privilegioId = null, CancellationToken cancellationToken = default)
        => await Consultar(rolId, privilegioId).ToListAsync(cancellationToken);

    public Task<PaginaDe<RolPrivilegio>> GetPaginaAsync(Paginacion pagina, Guid? rolId = null, Guid? privilegioId = null, CancellationToken cancellationToken = default)
        => Consultar(rolId, privilegioId).APaginaAsync(pagina, cancellationToken);

    private IQueryable<RolPrivilegio> Consultar(Guid? rolId, Guid? privilegioId)
    {
        var query = _context.RolPrivilegios.AsNoTracking();

        if (rolId is not null)
            query = query.Where(rp => rp.RolId == rolId);

        if (privilegioId is not null)
            query = query.Where(rp => rp.PrivilegioId == privilegioId);

        return query.OrderBy(rp => rp.RolPrivilegioId);
    }

    public Task<bool> AsignacionExistsAsync(Guid rolId, Guid privilegioId, Guid? excludeRolPrivilegioId = null, CancellationToken cancellationToken = default)
        => _context.RolPrivilegios.AnyAsync(
            rp => rp.RolId == rolId
                  && rp.PrivilegioId == privilegioId
                  && (excludeRolPrivilegioId == null || rp.RolPrivilegioId != excludeRolPrivilegioId),
            cancellationToken);

    public Task<bool> AsignadoARolDeEmpresaAsync(Guid privilegioId, CancellationToken cancellationToken = default)
        => _context.RolPrivilegios.AnyAsync(
            rp => rp.PrivilegioId == privilegioId
                  && _context.Roles.Any(r => r.RolId == rp.RolId && r.EmpresaId != null),
            cancellationToken);

    public async Task AddAsync(RolPrivilegio rolPrivilegio, CancellationToken cancellationToken = default)
        => await _context.RolPrivilegios.AddAsync(rolPrivilegio, cancellationToken);

    public async Task<IReadOnlyList<RolPrivilegio>> GetParaBorrarAsync(Guid? rolId = null, Guid? privilegioId = null, CancellationToken cancellationToken = default)
        => await _context.RolPrivilegios
            .Where(rp => (rolId == null || rp.RolId == rolId) && (privilegioId == null || rp.PrivilegioId == privilegioId))
            .ToListAsync(cancellationToken);

    public void Remove(RolPrivilegio rolPrivilegio)
        => _context.RolPrivilegios.Remove(rolPrivilegio);
}
