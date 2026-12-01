using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

internal sealed class OutboxMensajesEnMemoria : IOutboxMensajeRepository
{
    public List<OutboxMensaje> Mensajes { get; } = [];

    public Task<OutboxMensaje?> GetByIdAsync(Guid outboxMensajeId, CancellationToken cancellationToken = default)
        => Task.FromResult(Mensajes.FirstOrDefault(m => m.OutboxMensajeId == outboxMensajeId));

    public Task<IReadOnlyList<OutboxMensaje>> GetAllAsync(Guid? empresaId = null, EstadoOutbox? estado = null, int limite = 100, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<OutboxMensaje>>(Mensajes
            .Where(m => empresaId is null || m.EmpresaId == empresaId)
            .Where(m => estado is null || m.Estado == estado)
            .Take(limite)
            .ToList());

    public Task<IReadOnlyList<OutboxMensaje>> TomarPendientesAsync(int cantidad, DateTime ahora, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<OutboxMensaje>>(Mensajes
            .Where(m => m.EstaListo(ahora))
            .OrderBy(m => m.ProximoIntento)
            .Take(cantidad)
            .ToList());

    public Task<bool> ExistePendienteAsync(string tipo, Guid agregadoId, CancellationToken cancellationToken = default)
        => Task.FromResult(Mensajes.Any(m => m.Tipo == tipo && m.AgregadoId == agregadoId && m.Estado == EstadoOutbox.Pendiente));

    public Task AddAsync(OutboxMensaje mensaje, CancellationToken cancellationToken = default)
    {
        Mensajes.Add(mensaje);
        return Task.CompletedTask;
    }
}
