using System.Text.Json;
using System.Text.Json.Serialization;
using APIGasoline.Application.Common.Fechas;
using APIGasoline.Configuration;

namespace APIGasoline.Extensions;

/// <summary>
/// H-09: fechas del cuerpo JSON (ver <see cref="ConfiguracionFechas"/>).
/// - Lectura: con "Z" u offset se respeta la zona; sin zona se toma como hora de México. Siempre queda UTC.
/// - Escritura: UTC con "Z" si la petición trae <c>X-Formato-Fecha: utc</c>; si no, hora de México sin zona.
/// También aplica a DateTime? (System.Text.Json reutiliza el convertidor para el tipo anulable).
/// </summary>
/// <remarks>
/// System.Text.Json deja Kind = Utc las fechas con "Z", convierte a la hora local del proceso las que traen
/// offset (Kind = Local) y deja Unspecified las que no traen zona. <see cref="ZonaNegocio.DeLocalAUtc"/>
/// resuelve los tres casos sin depender de la zona del servidor.
/// </remarks>
public sealed class FechaJsonConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => ZonaNegocio.DeLocalAUtc(reader.GetDateTime());

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        var utc = ZonaNegocio.ComoUtc(value);

        if (FormatoFechas.SalidaUtc)
            writer.WriteStringValue(utc);                           // "2026-11-03T18:30:00Z"
        else
            writer.WriteStringValue(ZonaNegocio.DeUtcALocal(utc));  // "2026-11-03T12:30:00" (formato anterior)
    }
}
