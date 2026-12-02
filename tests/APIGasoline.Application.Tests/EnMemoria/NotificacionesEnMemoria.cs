using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

internal sealed class NotificacionesEnMemoria : INotificacionRepository
{
    public List<Notificacion> Notificaciones { get; } = [];

    public Task<Notificacion?> GetByIdAsync(Guid notificacionId, CancellationToken cancellationToken = default)
        => Task.FromResult(Notificaciones.FirstOrDefault(n => n.NotificacionId == notificacionId));

    public Task<IReadOnlyList<Notificacion>> GetAllAsync(
        Guid? empresaId = null,
        Guid? empleadoDestinatarioId = null,
        bool soloNoLeidas = false,
        TipoNotificacion? tipo = null,
        CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(NotificacionesEnMemoria), nameof(GetAllAsync));

    public Task<PaginaDe<Notificacion>> GetPaginaAsync(Paginacion pagina, Guid? empresaId = null, Guid? empleadoDestinatarioId = null, bool soloNoLeidas = false, TipoNotificacion? tipo = null, CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(NotificacionesEnMemoria), nameof(GetPaginaAsync));

    public Task<int> ContarNoLeidasAsync(Guid empleadoDestinatarioId, CancellationToken cancellationToken = default)
        => Task.FromResult(Notificaciones.Count(n => n.EmpleadoDestinatarioId == empleadoDestinatarioId && !n.Leida));

    public Task<IReadOnlyList<Notificacion>> GetNoLeidasAsync(Guid empleadoDestinatarioId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Notificacion>>(Notificaciones.Where(n => n.EmpleadoDestinatarioId == empleadoDestinatarioId && !n.Leida).ToList());

    public Task AddAsync(Notificacion notificacion, CancellationToken cancellationToken = default)
    {
        Notificaciones.Add(notificacion);
        return Task.CompletedTask;
    }

    public Task AddRangeAsync(IEnumerable<Notificacion> notificaciones, CancellationToken cancellationToken = default)
    {
        Notificaciones.AddRange(notificaciones);
        return Task.CompletedTask;
    }

    public void Remove(Notificacion notificacion) => Notificaciones.Remove(notificacion);
}
