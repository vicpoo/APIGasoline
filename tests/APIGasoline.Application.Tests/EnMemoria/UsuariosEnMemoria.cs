using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.ReadModels;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

/// <summary>Usuarios por id. El indexador permite guardar un usuario bajo el id que la prueba quiera.</summary>
internal sealed class UsuariosEnMemoria : IUsuarioRepository
{
    private readonly Dictionary<Guid, Usuario> _usuarios = [];

    public Usuario this[Guid usuarioId]
    {
        get => _usuarios[usuarioId];
        set => _usuarios[usuarioId] = value;
    }

    public bool Remove(Guid usuarioId) => _usuarios.Remove(usuarioId);

    public Task<Usuario?> GetByIdAsync(Guid usuarioId, CancellationToken cancellationToken = default)
        => Task.FromResult(_usuarios.GetValueOrDefault(usuarioId));

    public Task<Usuario?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
        => Task.FromResult(_usuarios.Values.FirstOrDefault(u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase)));

    public Task<PaginaDe<UsuarioListado>> GetPaginaAsync(Paginacion pagina, CancellationToken cancellationToken = default)
        => Task.FromResult(PaginaEnMemoria.De(_usuarios.Values
            .OrderBy(u => u.UsuarioId)
            .Select(u => new UsuarioListado(u.UsuarioId, u.Email, u.Estado, u.FechaRegistro, u.EmpresaId)), pagina));

    public Task<bool> ExistsAsync(Guid usuarioId, CancellationToken cancellationToken = default)
        => Task.FromResult(_usuarios.ContainsKey(usuarioId));

    public Task<bool> EmailExistsAsync(string email, Guid? excludeUsuarioId = null, CancellationToken cancellationToken = default)
        => Task.FromResult(_usuarios.Any(u =>
            u.Key != excludeUsuarioId && string.Equals(u.Value.Email, email, StringComparison.OrdinalIgnoreCase)));

    public Task AddAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        _usuarios[usuario.UsuarioId] = usuario;
        return Task.CompletedTask;
    }

    public void Remove(Usuario usuario)
    {
        foreach (var (id, _) in _usuarios.Where(u => ReferenceEquals(u.Value, usuario)).ToList())
            _usuarios.Remove(id);
    }
}
