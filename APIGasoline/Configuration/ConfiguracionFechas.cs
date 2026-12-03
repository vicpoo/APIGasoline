using System.Text.Json;
using APIGasoline.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace APIGasoline.Configuration;

/// <summary>
/// H-09: contrato de fechas de la API.
/// - La BD, el dominio y la lógica trabajan en UTC (ver ZonaNegocio).
/// - Entrada (JSON, formulario, query): una fecha con zona ("Z" u offset) se respeta; una sin zona se toma
///   como hora del centro de México, que es lo que mandaban los clientes antes. Todo queda en UTC.
/// - Salida: con el encabezado <c>X-Formato-Fecha: utc</c> las fechas van en UTC con "Z". Sin el encabezado
///   van en hora de México SIN zona, el formato anterior, para que las versiones de la app que leen la hora
///   tal cual del texto sigan mostrando la hora correcta. Los campos que terminan en "Utc" (expiración de
///   los tokens) van siempre en UTC con "Z".
/// - Cuando ya no queden versiones de la app sin el encabezado, la salida sin zona se retira (CHANGELOG).
/// </summary>
public static class ConfiguracionFechas
{
    /// <summary>Encabezado con el que el cliente pide las fechas en UTC.</summary>
    public const string EncabezadoFormato = "X-Formato-Fecha";

    /// <summary>Valor de <see cref="EncabezadoFormato"/> para recibir UTC con "Z".</summary>
    public const string FormatoUtc = "utc";

    public static void ConfigurarMvc(MvcOptions opciones)
        => opciones.ModelBinderProviders.Insert(0, new FechaModelBinderProvider());

    public static void ConfigurarJson(JsonSerializerOptions opciones)
        => opciones.Converters.Add(new FechaJsonConverter());

    /// <summary>
    /// Lee <see cref="EncabezadoFormato"/> en cada petición y deja el formato de salida en
    /// <see cref="FormatoFechas"/>. "Vary" avisa a cualquier caché que la respuesta depende del encabezado.
    /// </summary>
    public static IApplicationBuilder UsarFormatoFechas(this IApplicationBuilder app)
        => app.Use(async (contexto, siguiente) =>
        {
            FormatoFechas.SalidaUtc = string.Equals(
                contexto.Request.Headers[EncabezadoFormato], FormatoUtc, StringComparison.OrdinalIgnoreCase);
            contexto.Response.Headers.Append("Vary", EncabezadoFormato);
            await siguiente(contexto);
        });
}

/// <summary>
/// Formato de salida de las fechas de la petición en curso (lo fija <see cref="ConfiguracionFechas.UsarFormatoFechas"/>).
/// AsyncLocal: cada petición tiene el suyo y lo hereda todo lo que corre dentro de ella.
/// </summary>
public static class FormatoFechas
{
    private static readonly AsyncLocal<bool> Utc = new();

    /// <summary>true: UTC con "Z". false (por defecto): hora de México sin zona (formato anterior a H-09).</summary>
    public static bool SalidaUtc
    {
        get => Utc.Value;
        set => Utc.Value = value;
    }
}
