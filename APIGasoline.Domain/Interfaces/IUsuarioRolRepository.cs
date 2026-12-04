using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;

namespace APIGasoline.Domain.Interfaces;

public interface IUsuarioRolRepository
{
    Task<UsuarioRol?> GetByIdAsync(Guid usuarioRolId, CancellationToken cancellationToken = default);
    /// <summary>Una página de asignaciones de roles (H-24).</summary>
    Task<PaginaDe<UsuarioRol>> GetPaginaAsync(Paginacion pagina, Guid? usuarioId = null, Guid? rolId = null, CancellationToken cancellationToken = default);
    Task<bool> AsignacionExistsAsync(Guid usuarioId, Guid rolId, Guid? excludeUsuarioRolId = null, CancellationToken cancellationToken = default);
    Task AddAsync(UsuarioRol usuarioRol, CancellationToken cancellationToken = default);
    /// <summary>H-32: asignaciones con seguimiento, para borrarlas una por una (y auditarlas) antes de borrar el usuario o el rol.</summary>
    Task<IReadOnlyList<UsuarioRol>> GetParaBorrarAsync(Guid? usuarioId = null, Guid? rolId = null, CancellationToken cancellationToken = default);

    void Remove(UsuarioRol usuarioRol);
}
