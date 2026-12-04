using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace APIGasoline.Infrastructure.Persistence.Repositories;

internal sealed class UsuarioRolRepository : IUsuarioRolRepository
{
    private readonly AppDbContext _context;

    public UsuarioRolRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<UsuarioRol?> GetByIdAsync(Guid usuarioRolId, CancellationToken cancellationToken = default)
        => _context.UsuarioRoles.FirstOrDefaultAsync(ur => ur.UsuarioRolId == usuarioRolId, cancellationToken);

    public async Task<PaginaDe<UsuarioRol>> GetPaginaAsync(Paginacion pagina, Guid? usuarioId = null, Guid? rolId = null, CancellationToken cancellationToken = default)
    {
        var query = _context.UsuarioRoles.AsNoTracking();

        if (usuarioId is not null)
            query = query.Where(ur => ur.UsuarioId == usuarioId);

        if (rolId is not null)
            query = query.Where(ur => ur.RolId == rolId);

        return await query
            .OrderBy(ur => ur.UsuarioRolId)
            .APaginaAsync(pagina, cancellationToken);
    }

    public Task<bool> AsignacionExistsAsync(Guid usuarioId, Guid rolId, Guid? excludeUsuarioRolId = null, CancellationToken cancellationToken = default)
        => _context.UsuarioRoles.AnyAsync(
            ur => ur.UsuarioId == usuarioId
                  && ur.RolId == rolId
                  && (excludeUsuarioRolId == null || ur.UsuarioRolId != excludeUsuarioRolId),
            cancellationToken);

    public async Task AddAsync(UsuarioRol usuarioRol, CancellationToken cancellationToken = default)
        => await _context.UsuarioRoles.AddAsync(usuarioRol, cancellationToken);

    public async Task<IReadOnlyList<UsuarioRol>> GetParaBorrarAsync(Guid? usuarioId = null, Guid? rolId = null, CancellationToken cancellationToken = default)
        => await _context.UsuarioRoles
            .Where(ur => (usuarioId == null || ur.UsuarioId == usuarioId) && (rolId == null || ur.RolId == rolId))
            .ToListAsync(cancellationToken);

    public void Remove(UsuarioRol usuarioRol)
        => _context.UsuarioRoles.Remove(usuarioRol);
}
