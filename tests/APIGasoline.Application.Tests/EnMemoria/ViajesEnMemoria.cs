using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

internal sealed class ViajesEnMemoria : IViajeRepository
{
    public List<Viaje> Viajes { get; } = [];

    public Task<Viaje?> GetByIdAsync(Guid viajeId, CancellationToken cancellationToken = default)
        => Task.FromResult(Viajes.FirstOrDefault(v => v.ViajeId == viajeId));

    public Task<IReadOnlyList<Viaje>> GetAllAsync(
        Guid? empresaId = null,
        Guid? carroId = null,
        Guid? empleadoOperadorId = null,
        Guid? solicitudReservaId = null,
        EstadoViaje? estado = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Viaje>>(Filtrar(empresaId, carroId, empleadoOperadorId, solicitudReservaId, estado).ToList());

    public Task<PaginaDe<Viaje>> GetPaginaAsync(Paginacion pagina, Guid? empresaId = null, Guid? carroId = null, Guid? empleadoOperadorId = null, Guid? solicitudReservaId = null, EstadoViaje? estado = null, CancellationToken cancellationToken = default)
        => throw NoImplementado.En(nameof(ViajesEnMemoria), nameof(GetPaginaAsync));

    public Task<bool> ExisteEnCursoPorCarroAsync(Guid carroId, CancellationToken cancellationToken = default)
        => Task.FromResult(Viajes.Any(v => v.CarroId == carroId && v.EstaEnCurso));

    public Task<Viaje?> GetEnCursoPorCarroAsync(Guid carroId, CancellationToken cancellationToken = default)
        => Task.FromResult(Viajes.FirstOrDefault(v => v.CarroId == carroId && v.EstaEnCurso));

    public Task<bool> ExisteEnCursoPorSolicitudAsync(Guid solicitudReservaId, CancellationToken cancellationToken = default)
        => Task.FromResult(Viajes.Any(v => v.SolicitudReservaId == solicitudReservaId && v.EstaEnCurso));

    public Task<bool> ExistsByCarroAsync(Guid carroId, CancellationToken cancellationToken = default)
        => Task.FromResult(Viajes.Any(v => v.CarroId == carroId));

    public Task<bool> ExistsByCentroCostoAsync(Guid centroCostoId, CancellationToken cancellationToken = default)
        => Task.FromResult(Viajes.Any(v => v.CentroCostoId == centroCostoId));

    public Task<bool> ExistsBySolicitudAsync(Guid solicitudReservaId, CancellationToken cancellationToken = default)
        => Task.FromResult(Viajes.Any(v => v.SolicitudReservaId == solicitudReservaId));

    public Task AddAsync(Viaje viaje, CancellationToken cancellationToken = default)
    {
        Viajes.Add(viaje);
        return Task.CompletedTask;
    }

    public void Remove(Viaje viaje) => Viajes.Remove(viaje);

    private IEnumerable<Viaje> Filtrar(Guid? empresaId, Guid? carroId, Guid? empleadoOperadorId, Guid? solicitudReservaId, EstadoViaje? estado)
        => Viajes
            .Where(v => empresaId is null || v.EmpresaId == empresaId)
            .Where(v => carroId is null || v.CarroId == carroId)
            .Where(v => empleadoOperadorId is null || v.EmpleadoOperadorId == empleadoOperadorId)
            .Where(v => solicitudReservaId is null || v.SolicitudReservaId == solicitudReservaId)
            .Where(v => estado is null || v.Estado == estado)
            .OrderByDescending(v => v.FechaInicio);
}
