using System.Text.Json;
using System.Text.Json.Serialization;

namespace APIGasoline.Application.Common.Fechas;

/// <summary>
/// H-09: para los campos que siempre van en UTC con "Z" (expiraEnUtc, refreshExpiraEnUtc), sin importar el
/// formato que pida el cliente. Se pone con [JsonConverter] en la propiedad y gana sobre el convertidor global.
/// </summary>
internal sealed class FechaUtcJsonConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => ZonaNegocio.DeLocalAUtc(reader.GetDateTime());

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        => writer.WriteStringValue(ZonaNegocio.ComoUtc(value));
}
