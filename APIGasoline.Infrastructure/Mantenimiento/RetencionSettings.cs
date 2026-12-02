namespace APIGasoline.Infrastructure.Mantenimiento;

/// <summary>
/// Sección "Retencion" (H-32): cuánto se guardan los datos técnicos que crecen sin fin. La bitácora de
/// auditoría (auditoria_evento) NO se purga: es la evidencia de los cambios y su retención la decide el negocio.
/// </summary>
public sealed class RetencionSettings
{
    public const string SectionName = "Retencion";

    public bool Habilitada { get; set; } = true;

    /// <summary>Mensajes del outbox ya enviados o descartados, después de estos días.</summary>
    public int OutboxDias { get; set; } = 30;

    /// <summary>Notificaciones ya leídas, después de estos días.</summary>
    public int NotificacionesLeidasDias { get; set; } = 90;

    /// <summary>Filas por DELETE: lotes cortos para no bloquear la tabla ni llenar el log de transacciones.</summary>
    public int TamanoLote { get; set; } = 1000;

    public int IntervaloHoras { get; set; } = 24;

    public void Validar()
    {
        if (OutboxDias < 1 || NotificacionesLeidasDias < 1)
            throw new InvalidOperationException("Retencion:OutboxDias y Retencion:NotificacionesLeidasDias deben ser mayores a cero.");

        if (TamanoLote is < 1 or > 50_000)
            throw new InvalidOperationException("Retencion:TamanoLote debe estar entre 1 y 50000.");

        if (IntervaloHoras < 1)
            throw new InvalidOperationException("Retencion:IntervaloHoras debe ser mayor a cero.");
    }
}
