using APIGasoline.Domain.ReadModels;
using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;

namespace APIGasoline.Domain.Interfaces;

public interface IUsuarioRepository
{
    Task<Usuario?> GetByIdAsync(Guid usuarioId, CancellationToken cancellationToken = default);
    Task<Usuario?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    /// <summary>
    /// H-24: una página del listado, proyectada en SQL sin el hash de la contraseña (antes se cargaban las
    /// entidades completas y se mapeaban después).
    /// </summary>
    Task<PaginaDe<UsuarioListado>> GetPaginaAsync(Paginacion pagina, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(Guid usuarioId, CancellationToken cancellationToken = default);
    Task<bool> EmailExistsAsync(string email, Guid? excludeUsuarioId = null, CancellationToken cancellationToken = default);
    Task AddAsync(Usuario usuario, CancellationToken cancellationToken = default);
    void Remove(Usuario usuario);
}
