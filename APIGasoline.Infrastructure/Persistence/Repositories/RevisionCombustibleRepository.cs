using APIGasoline.Domain.Interfaces;
using APIGasoline.Domain.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace APIGasoline.Infrastructure.Persistence.Repositories;

/// <summary>Consultas de solo lectura para la revisión de combustible.</summary>
internal sealed class RevisionCombustibleRepository : IRevisionCombustibleRepository
{
    private readonly AppDbContext _context;

    public RevisionCombustibleRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<ViajeRevision>> GetViajesAsync(
        Guid? empresaId,
        Guid? carroId,
        DateTime desde,
        DateTime hasta,
        CancellationToken cancellationToken = default)
    {
        var viajes = _context.Viajes.AsNoTracking()
            .Where(v => v.FechaInicio >= desde && v.FechaInicio <= hasta);

        if (empresaId is not null)
            viajes = viajes.Where(v => v.EmpresaId == empresaId);

        if (carroId is not null)
            viajes = viajes.Where(v => v.CarroId == carroId);

        // LEFT JOIN con ruta_procesada (puede no existir todavía)
        var consulta =
            from v in viajes
            join r in _context.RutasProcesadas.AsNoTracking() on v.ViajeId equals r.ViajeId into rutas
            from r in rutas.DefaultIfEmpty()
            orderby v.FechaInicio
            select new ViajeRevision(
                v.ViajeId,
                v.EmpresaId,
                v.CarroId,
                v.EmpleadoOperadorId,
                v.FechaInicio,
                v.FechaFin,
                v.KilometrajeInicial,
                v.KilometrajeFinal,
                v.Estado,
                v.MotivoInterrupcion,
                v.Corregido,
                r == null ? (bool?)null : r.AlertaKilometraje,
                r == null ? null : r.DiferenciaKm,
                r == null ? null : r.DiferenciaPorcentaje);

        return await consulta.ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CargaRevision>> GetCargasAsync(IReadOnlyCollection<Guid> viajeIds, CancellationToken cancellationToken = default)
    {
        if (viajeIds.Count == 0)
            return [];

        // H-33: por lotes, para no pasar el límite de 2100 parámetros de SQL Server con muchos viajes
        var cargas = new List<CargaRevision>();

        foreach (var lote in LotesSql.De(viajeIds))
        {
            cargas.AddRange(await _context.CargasCombustible.AsNoTracking()
                .Where(c => lote.Contains(c.ViajeId))
                .Select(c => new CargaRevision(
                    c.CargaCombustibleId,
                    c.ViajeId,
                    c.Litros,
                    c.Monto,
                    c.FechaCarga,
                    c.FechaSubidaComprobante,
                    c.Corregido))
                .ToListAsync(cancellationToken));
        }

        return cargas.OrderBy(c => c.FechaCarga).ToList();
    }

    public async Task<IReadOnlyList<CarroRevision>> GetCarrosAsync(IReadOnlyCollection<Guid> carroIds, CancellationToken cancellationToken = default)
    {
        if (carroIds.Count == 0)
            return [];

        var carros = new List<CarroRevision>();

        foreach (var lote in LotesSql.De(carroIds))
        {
            carros.AddRange(await _context.Carros.AsNoTracking()
                .Where(c => lote.Contains(c.CarroId))
                .Select(c => new CarroRevision(c.CarroId, c.Placas, c.CapacidadTanque))
                .ToListAsync(cancellationToken));
        }

        return carros;
    }

    public async Task<IReadOnlyDictionary<Guid, decimal>> GetUltimoKilometrajePorCarroAsync(
        IReadOnlyCollection<Guid> carroIds,
        DateTime antesDe,
        CancellationToken cancellationToken = default)
    {
        var resultado = new Dictionary<Guid, decimal>();

        // H-33: una consulta por lote de carros (antes una por carro). Para cada carro, el viaje más reciente
        // antes de la fecha con kilometraje final (subconsulta correlacionada sobre el índice carro + fecha).
        foreach (var lote in LotesSql.De(carroIds))
        {
            var filas = await _context.Viajes.AsNoTracking()
                .Where(v => lote.Contains(v.CarroId) && v.FechaInicio < antesDe && v.KilometrajeFinal != null)
                .Where(v => v.FechaInicio == _context.Viajes
                    .Where(o => o.CarroId == v.CarroId && o.FechaInicio < antesDe && o.KilometrajeFinal != null)
                    .Max(o => o.FechaInicio))
                .Select(v => new { v.CarroId, v.FechaInicio, v.ViajeId, v.KilometrajeFinal })
                .ToListAsync(cancellationToken);

            // Dos viajes del mismo carro con la misma hora de inicio (no debería pasar): gana el de mayor id
            foreach (var fila in filas.OrderBy(f => f.ViajeId))
                resultado[fila.CarroId] = fila.KilometrajeFinal!.Value;
        }

        return resultado;
    }
}
