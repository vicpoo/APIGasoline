using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace APIGasoline.Infrastructure.Storage;

/// <summary>
/// H-30: columnas que guardan llaves de MinIO. Incluye los registros borrados lógicamente (siguen usando su
/// archivo). Lo usan el worker del outbox y la conciliación, que corren sin usuario y ven todas las empresas. Si una tabla nueva guarda archivos, va aquí (lo revisa
/// ReferenciasArchivoTests): de lo contrario el borrado diferido o la conciliación podrían borrar un archivo en uso.
/// </summary>
internal sealed class ReferenciasArchivo : IReferenciasArchivo
{
    private readonly AppDbContext _context;

    public ReferenciasArchivo(AppDbContext context) => _context = context;

    public async Task<bool> EstaReferenciadaAsync(string llave, CancellationToken cancellationToken = default)
        => await _context.Carros.IgnoreQueryFilters([FiltrosConsulta.Eliminado]).AnyAsync(c => c.FotoVehiculo == llave, cancellationToken)
           || await _context.Empleados.IgnoreQueryFilters([FiltrosConsulta.Eliminado]).AnyAsync(e => e.FotoPerfil == llave || e.FotoLicencia == llave, cancellationToken)
           || await _context.Viajes.IgnoreQueryFilters([FiltrosConsulta.Eliminado]).AnyAsync(v => v.FotoTableroInicial == llave || v.FotoTableroFinal == llave, cancellationToken)
           || await _context.CargasCombustible.IgnoreQueryFilters([FiltrosConsulta.Eliminado]).AnyAsync(c => c.FotoComprobante == llave, cancellationToken)
           || await _context.CambiosEstatusCarro.IgnoreQueryFilters([FiltrosConsulta.Eliminado]).AnyAsync(c => c.FotoEvidencia == llave, cancellationToken);

    public async Task<IReadOnlySet<string>> GetLlavesEnUsoAsync(CancellationToken cancellationToken = default)
    {
        var llaves = new HashSet<string>(StringComparer.Ordinal);

        llaves.UnionWith(await _context.Carros.IgnoreQueryFilters([FiltrosConsulta.Eliminado]).Where(c => c.FotoVehiculo != null).Select(c => c.FotoVehiculo!).ToListAsync(cancellationToken));
        llaves.UnionWith(await _context.Empleados.IgnoreQueryFilters([FiltrosConsulta.Eliminado]).Where(e => e.FotoPerfil != null).Select(e => e.FotoPerfil!).ToListAsync(cancellationToken));
        llaves.UnionWith(await _context.Empleados.IgnoreQueryFilters([FiltrosConsulta.Eliminado]).Where(e => e.FotoLicencia != null).Select(e => e.FotoLicencia!).ToListAsync(cancellationToken));
        llaves.UnionWith(await _context.Viajes.IgnoreQueryFilters([FiltrosConsulta.Eliminado]).Where(v => v.FotoTableroInicial != null).Select(v => v.FotoTableroInicial!).ToListAsync(cancellationToken));
        llaves.UnionWith(await _context.Viajes.IgnoreQueryFilters([FiltrosConsulta.Eliminado]).Where(v => v.FotoTableroFinal != null).Select(v => v.FotoTableroFinal!).ToListAsync(cancellationToken));
        llaves.UnionWith(await _context.CargasCombustible.IgnoreQueryFilters([FiltrosConsulta.Eliminado]).Select(c => c.FotoComprobante).ToListAsync(cancellationToken));
        llaves.UnionWith(await _context.CambiosEstatusCarro.IgnoreQueryFilters([FiltrosConsulta.Eliminado]).Where(c => c.FotoEvidencia != null).Select(c => c.FotoEvidencia!).ToListAsync(cancellationToken));

        return llaves;
    }
}
