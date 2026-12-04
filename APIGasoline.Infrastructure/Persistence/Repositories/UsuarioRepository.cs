using APIGasoline.Domain.Common;
using APIGasoline.Domain.ReadModels;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace APIGasoline.Infrastructure.Persistence.Repositories;

internal sealed class UsuarioRepository : IUsuarioRepository
{
    private readonly AppDbContext _context;

    public UsuarioRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<Usuario?> GetByIdAsync(Guid usuarioId, CancellationToken cancellationToken = default)
        => _context.Usuarios.FirstOrDefaultAsync(u => u.UsuarioId == usuarioId, cancellationToken);

    public Task<Usuario?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
        => _context.Usuarios.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

    public Task<PaginaDe<UsuarioListado>> GetPaginaAsync(Paginacion pagina, CancellationToken cancellationToken = default)
        => _context.Usuarios
            .AsNoTracking()
            .OrderBy(u => u.UsuarioId)
            .Select(u => new UsuarioListado(u.UsuarioId, u.Email, u.Estado, u.FechaRegistro, u.EmpresaId))
            .APaginaAsync(pagina, cancellationToken);

    public Task<bool> ExistsAsync(Guid usuarioId, CancellationToken cancellationToken = default)
        => _context.Usuarios.AnyAsync(u => u.UsuarioId == usuarioId, cancellationToken);

    // Sin el filtro por empresa: el correo es único en toda la BD (uq_usuario_email). Solo devuelve sí/no.
    public Task<bool> EmailExistsAsync(string email, Guid? excludeUsuarioId = null, CancellationToken cancellationToken = default)
        => _context.Usuarios.IgnoreQueryFilters([FiltrosConsulta.Empresa]).AnyAsync(
            u => u.Email == email && (excludeUsuarioId == null || u.UsuarioId != excludeUsuarioId),
            cancellationToken);

    public async Task AddAsync(Usuario usuario, CancellationToken cancellationToken = default)
        => await _context.Usuarios.AddAsync(usuario, cancellationToken);

    public void Remove(Usuario usuario)
        => _context.Usuarios.Remove(usuario);
}
