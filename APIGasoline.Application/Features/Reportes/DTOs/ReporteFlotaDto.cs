using APIGasoline.Domain.Enums;

namespace APIGasoline.Application.Features.Reportes.DTOs;

/// <summary>
/// Reporte de la flota: por cada carro, cuántos km recorrió, cuántas cargas se le hicieron y
/// cuánto dinero se gastó, más los totales. Lo usa la app (vista previa) y los archivos PDF / Excel.
/// </summary>
public record ReporteFlotaDto(
    Guid? EmpresaId,
    string Empresa,
    /// <summary>null = toda la flota.</summary>
    Guid? CarroId,
    /// <summary>Inicio efectivo del periodo (siempre viene; sin fechas en la petición es un mes antes de "hasta").</summary>
    DateTime Desde,
    /// <summary>Fin efectivo del periodo (sin "hasta" en la petición es el momento de generarlo).</summary>
    DateTime Hasta,
    DateTime GeneradoEn,
    ResumenFlotaDto Resumen,
    /// <summary>Ordenados del que más gastó al que menos.</summary>
    IReadOnlyList<CarroReporteDto> Carros,
    /// <summary>Cada carga del periodo con su centro de costos (de la más antigua a la más reciente).</summary>
    IReadOnlyList<CargaReporteDto>? DetalleCargas = null,
    /// <summary>
    /// H-08: true si la petición no traía "desde" y se usó el periodo por defecto (un mes). La API no
    /// calcula "todo el historial": el máximo es 366 días. El cliente debe mostrar Desde y Hasta.
    /// </summary>
    bool PeriodoPorDefecto = false);

/// <summary>Una carga de gasolina en el detalle del reporte.</summary>
public record CargaReporteDto(
    Guid CargaCombustibleId,
    DateTime FechaCarga,
    Guid CarroId,
    string Placas,
    string Vehiculo,
    decimal Litros,
    decimal? Monto,
    /// <summary>"CLAVE · Nombre" del centro de costos (el de la carga o, si no tiene, el del viaje); null = sin centro.</summary>
    string? CentroCosto,
    /// <summary>Dónde se hizo la carga (null = sin ubicación). En el PDF / Excel es un enlace a Google Maps.</summary>
    decimal? Latitud = null,
    decimal? Longitud = null);

public record ResumenFlotaDto(
    int Carros,
    /// <summary>Carros con al menos un viaje o una carga en el periodo.</summary>
    int CarrosConActividad,
    int Viajes,
    /// <summary>Km por odómetro (km final - km inicial de los viajes cerrados).</summary>
    decimal KmRecorridos,
    /// <summary>Km medidos por GPS (rutas procesadas).</summary>
    decimal KmGps,
    int Cargas,
    decimal Litros,
    decimal Gasto,
    decimal? PrecioPromedioLitro,
    decimal? RendimientoKmPorLitro,
    decimal? CostoPorKm);

public record CarroReporteDto(
    Guid CarroId,
    string Placas,
    string Marca,
    string Modelo,
    int? Anio,
    EstadoCarro Estado,
    bool DadoDeBaja,
    /// <summary>Odómetro actual del carro (no depende del periodo).</summary>
    decimal KilometrajeActual,
    int Viajes,
    decimal KmRecorridos,
    decimal KmGps,
    int Cargas,
    decimal Litros,
    decimal Gasto,
    decimal? RendimientoKmPorLitro,
    decimal? CostoPorKm,
    DateTime? UltimoViaje);

public enum FormatoReporte
{
    Pdf = 0,
    Excel = 1
}

/// <summary>Archivo listo para descargar.</summary>
public record ArchivoReporte(byte[] Contenido, string TipoContenido, string NombreArchivo);
