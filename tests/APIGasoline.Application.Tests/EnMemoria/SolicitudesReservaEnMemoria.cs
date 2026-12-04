using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

internal sealed class SolicitudesReservaEnMemoria : ISolicitudReservaRepository
{
    public List<SolicitudReserva> Solicitudes { get; } = [];

    public Task<SolicitudReserva?> GetByIdAsync(Guid solicitudReservaId, CancellationToken cancellationToken = default)
        => Task.FromResult(Solicitudes.FirstOrDefault(s => s.SolicitudReservaId == solicitudReservaId));

    public Task<IReadOnlyList<SolicitudReserva>> GetAllAsync(
        Guid? empresaId = null,
        Guid? carroId = null,
        Guid? empleadoSolicitanteId = null,
        EstadoSolicitudReserva? estado = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<SolicitudReserva>>(Solicitudes
            .Where(s => empresaId is null || s.EmpresaId == empresaId)
            .Where(s => carroId is null || s.CarroId == carroId)
            .Where(s => empleadoSolicitanteId is null || s.EmpleadoSolicitanteId == empleadoSolicitanteId)
            .Where(s => estado is null || s.Estado == estado)
            .ToList());

    public Task<PaginaDe<SolicitudReserva>> GetPaginaAsync(Paginacion pagina, Guid? empresaId = null, Guid? carroId = null, Guid? empleadoSolicitanteId = null, EstadoSolicitudReserva? estado = null, CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(SolicitudesReservaEnMemoria), nameof(GetPaginaAsync));

    public Task<IReadOnlyList<SolicitudReserva>> GetPendientesByCarroAsync(Guid carroId, Guid excludeSolicitudReservaId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<SolicitudReserva>>(Solicitudes
            .Where(s => s.CarroId == carroId && s.SolicitudReservaId != excludeSolicitudReservaId && s.Estado == EstadoSolicitudReserva.Pendiente)
            .ToList());

    public Task<Guid?> GetIdPendienteAsync(Guid empleadoSolicitanteId, Guid carroId, CancellationToken cancellationToken = default)
        => Task.FromResult(Solicitudes
            .Where(s => s.EmpleadoSolicitanteId == empleadoSolicitanteId && s.CarroId == carroId && s.Estado == EstadoSolicitudReserva.Pendiente)
            .Select(s => (Guid?)s.SolicitudReservaId)
            .FirstOrDefault());

    public Task<bool> ExistsByCarroAsync(Guid carroId, CancellationToken cancellationToken = default)
        => Task.FromResult(Solicitudes.Any(s => s.CarroId == carroId));

    public Task<SolicitudReserva?> GetAprobadaByCarroAsync(Guid carroId, CancellationToken cancellationToken = default)
        => Task.FromResult(Solicitudes.FirstOrDefault(s => s.CarroId == carroId && s.Estado == EstadoSolicitudReserva.Aprobada));

    public Task AddAsync(SolicitudReserva solicitudReserva, CancellationToken cancellationToken = default)
    {
        Solicitudes.Add(solicitudReserva);
        return Task.CompletedTask;
    }

    public void Remove(SolicitudReserva solicitudReserva) => Solicitudes.Remove(solicitudReserva);
}
