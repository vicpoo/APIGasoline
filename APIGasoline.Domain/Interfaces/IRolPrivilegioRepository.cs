using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;

namespace APIGasoline.Domain.Interfaces;

public interface IRolPrivilegioRepository
{
    Task<RolPrivilegio?> GetByIdAsync(Guid rolPrivilegioId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RolPrivilegio>> GetAllAsync(Guid? rolId = null, Guid? privilegioId = null, CancellationToken cancellationToken = default);

    /// <summary>Una página de privilegios asignados (H-24).</summary>
    Task<PaginaDe<RolPrivilegio>> GetPaginaAsync(Paginacion pagina, Guid? rolId = null, Guid? privilegioId = null, CancellationToken cancellationToken = default);
    Task<bool> AsignacionExistsAsync(Guid rolId, Guid privilegioId, Guid? excludeRolPrivilegioId = null, CancellationToken cancellationToken = default);

    /// <summary>true si el privilegio está asignado a algún rol exclusivo de una empresa.</summary>
    Task<bool> AsignadoARolDeEmpresaAsync(Guid privilegioId, CancellationToken cancellationToken = default);

    Task AddAsync(RolPrivilegio rolPrivilegio, CancellationToken cancellationToken = default);
    /// <summary>H-32: asignaciones con seguimiento, para borrarlas (y auditarlas) antes de borrar el rol o el privilegio.</summary>
    Task<IReadOnlyList<RolPrivilegio>> GetParaBorrarAsync(Guid? rolId = null, Guid? privilegioId = null, CancellationToken cancellationToken = default);

    void Remove(RolPrivilegio rolPrivilegio);
}
