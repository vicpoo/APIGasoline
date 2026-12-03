using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace APIGasoline.Infrastructure.Persistence.Converters;

/// <summary>
/// H-09: todas las columnas de fecha y hora (datetime2) guardan UTC.
/// - Al guardar (y en los parámetros de las consultas): una fecha Local se pasa a UTC; Utc y Unspecified se
///   guardan tal cual (por convención, una fecha sin zona dentro de la API ya es UTC).
/// - Al leer: la fecha sale con Kind = Utc, así el resto de la API (JSON, reportes, tokens) sabe qué es.
/// Se aplica a DateTime y DateTime? (la configuración de un tipo de valor cubre también su versión anulable).
/// </summary>
internal sealed class FechaUtcConverter : ValueConverter<DateTime, DateTime>
{
    public FechaUtcConverter()
        : base(
            fecha => fecha.Kind == DateTimeKind.Local ? fecha.ToUniversalTime() : fecha,
            fecha => DateTime.SpecifyKind(fecha, DateTimeKind.Utc))
    {
    }
}
