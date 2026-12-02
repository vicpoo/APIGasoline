using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace APIGasoline.Infrastructure.Persistence.Repositories;

internal sealed class PrivilegioRepository : IPrivilegioRepository
{
    private readonly AppDbContext _context;

    public PrivilegioRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<Privilegio?> GetByIdAsync(Guid privilegioId, CancellationToken cancellationToken = default)
        => _context.Privilegios.FirstOrDefaultAsync(p => p.PrivilegioId == privilegioId, cancellationToken);

    public async Task<IReadOnlyList<Privilegio>> GetAllAsync(string? modulo = null, CancellationToken cancellationToken = default)
    {
        var query = _context.Privilegios.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(modulo))
        {
            var normalizado = modulo.Trim().ToLowerInvariant();
            query = query.Where(p => p.Modulo == normalizado);
        }

        return await query
            .OrderBy(p => p.Modulo)
            .ThenBy(p => p.Clave)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> ExistsAsync(Guid privilegioId, CancellationToken cancellationToken = default)
        => _context.Privilegios.AnyAsync(p => p.PrivilegioId == privilegioId, cancellationToken);

    public Task<bool> ClaveExistsAsync(string clave, CancellationToken cancellationToken = default)
        => _context.Privilegios.AnyAsync(p => p.Clave == clave, cancellationToken);

    public async Task<IReadOnlyList<string>> GetClavesActivasByRolesAsync(IReadOnlyList<Guid> rolIds, CancellationToken cancellationToken = default)
    {
        if (rolIds.Count == 0)
            return Array.Empty<string>();

        var ids = rolIds.ToList();

        return await _context.Privilegios
            .AsNoTracking()
            .Where(p => p.Activo
                        && _context.RolPrivilegios.Any(rp => ids.Contains(rp.RolId) && rp.PrivilegioId == p.PrivilegioId
                            // H-34c: un privilegio de plataforma solo cuenta si viene de un rol global
                            && (p.Ambito == AmbitoPrivilegio.Empresa || _context.Roles.Any(r => r.RolId == rp.RolId && r.EmpresaId == null))))
            .Select(p => p.Clave)
            .Distinct()
            .OrderBy(clave => clave)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Claves que el usuario tiene de verdad. H-34c: un privilegio de plataforma (plataforma.multiempresa,
    /// empresa.crear...) solo cuenta si viene de un rol global; si por algún camino quedara asignado a un
    /// rol de empresa, aquí se ignora (antes bastaba con que existiera la fila en rol_privilegio).
    /// </summary>
    public async Task<IReadOnlyList<string>> GetClavesEfectivasAsync(Guid usuarioId, Guid? empresaId, CancellationToken cancellationToken = default)
        => await _context.Privilegios
            .AsNoTracking()
            .Where(p => p.Activo
                        && _context.Usuarios.Any(u => u.UsuarioId == usuarioId && u.Estado == EstadoUsuario.Activo)
                        && _context.RolPrivilegios.Any(rp => rp.PrivilegioId == p.PrivilegioId
                            && _context.Roles.Any(r => r.RolId == rp.RolId
                                && r.Activo
                                && (r.EmpresaId == null || r.EmpresaId == empresaId)
                                && (p.Ambito == AmbitoPrivilegio.Empresa || r.EmpresaId == null)
                                && _context.UsuarioRoles.Any(ur => ur.UsuarioId == usuarioId && ur.RolId == r.RolId))))
            .Select(p => p.Clave)
            .Distinct()
            .ToListAsync(cancellationToken);

    public async Task AddAsync(Privilegio privilegio, CancellationToken cancellationToken = default)
        => await _context.Privilegios.AddAsync(privilegio, cancellationToken);

    public void Remove(Privilegio privilegio)
        => _context.Privilegios.Remove(privilegio);
}
