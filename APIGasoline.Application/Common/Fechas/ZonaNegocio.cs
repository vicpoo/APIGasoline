namespace APIGasoline.Application.Common.Fechas;

/// <summary>
/// H-09: la BD, el dominio y la lógica trabajan en UTC. La zona de negocio (hora del centro de México) solo
/// se usa en los bordes: para mostrar una fecha (reportes, mensajes, la salida de la API para clientes que
/// todavía no piden UTC), para leer una fecha que el cliente mandó sin zona, y para los cálculos de
/// calendario ("el año en curso", "el día de hoy").
/// No depende de la zona del servidor: el contenedor puede correr en cualquier TZ.
/// </summary>
public static class ZonaNegocio
{
    /// <summary>Zona IANA del negocio. México no tiene horario de verano desde octubre de 2022: siempre UTC-6.</summary>
    public const string Id = "America/Mexico_City";

    public static TimeZoneInfo Zona { get; } = Resolver();

    /// <summary>
    /// Fecha que viene del reloj o de la BD (UTC) a la hora de México. Convención: Unspecified se toma como UTC,
    /// porque así salen de la BD las columnas datetime2. El resultado es Unspecified (hora local sin zona).
    /// </summary>
    public static DateTime DeUtcALocal(DateTime fecha) => fecha.Kind switch
    {
        DateTimeKind.Local => TimeZoneInfo.ConvertTime(fecha, Zona),
        _ => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(fecha, DateTimeKind.Utc), Zona),
    };

    /// <summary>
    /// Fecha que mandó un cliente a UTC. Con zona ("Z" o un offset) se respeta; sin zona (Unspecified) se toma
    /// como hora de México, que es lo que mandaban la app y la web antes de H-09. El resultado es Kind = Utc.
    /// </summary>
    public static DateTime DeLocalAUtc(DateTime fecha) => fecha.Kind switch
    {
        DateTimeKind.Utc => fecha,
        DateTimeKind.Local => fecha.ToUniversalTime(),
        _ => TimeZoneInfo.ConvertTimeToUtc(fecha, Zona),
    };

    /// <summary>Asegura Kind = Utc sin mover la hora (Local se convierte; Unspecified se toma como UTC).</summary>
    public static DateTime ComoUtc(DateTime fecha) => fecha.Kind switch
    {
        DateTimeKind.Utc => fecha,
        DateTimeKind.Local => fecha.ToUniversalTime(),
        _ => DateTime.SpecifyKind(fecha, DateTimeKind.Utc),
    };

    /// <summary>El día de calendario en México para un instante UTC (a las 20:00 del 31 de dic en México ya es 1 de ene en UTC).</summary>
    public static DateOnly Hoy(DateTime utcAhora) => DateOnly.FromDateTime(DeUtcALocal(utcAhora));

    private static TimeZoneInfo Resolver()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(Id);
        }
        catch (TimeZoneNotFoundException) when (TimeZoneInfo.TryConvertIanaIdToWindowsId(Id, out var idWindows))
        {
            // Windows sin ICU: "Central Standard Time (Mexico)"
            return TimeZoneInfo.FindSystemTimeZoneById(idWindows!);
        }
    }
}
