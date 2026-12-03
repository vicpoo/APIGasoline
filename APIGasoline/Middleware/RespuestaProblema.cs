using System.Text.Json;
using APIGasoline.Application.Common.Fechas;
using APIGasoline.Configuration;
using Microsoft.AspNetCore.Mvc;

namespace APIGasoline.Middleware;

/// <summary>
/// El único formato de error de la API: ProblemDetails (application/problem+json) con "detail" en
/// español y la extensión "codigo" siempre presente (ver CodigosError y CodigosConflicto).
/// Lo usan el middleware de excepciones, la validación automática del modelo, la autorización
/// (401 / 403) y el límite de peticiones (429).
/// </summary>
public static class RespuestaProblema
{
    public const string TipoContenido = "application/problem+json";

    public static ProblemDetails Crear(
        int status,
        string titulo,
        string detalle,
        string codigo,
        IReadOnlyDictionary<string, object?>? datos = null)
    {
        var problema = new ProblemDetails
        {
            Status = status,
            Title = titulo,
            Detail = detalle
        };

        problema.Extensions["codigo"] = codigo;

        if (datos is not null)
        {
            foreach (var (clave, valor) in datos)
            {
                // "codigo" no se puede pisar con los datos del conflicto
                if (clave != "codigo")
                    problema.Extensions[clave] = ComoJson(valor);
            }
        }

        return problema;
    }

    /// <summary>
    /// El cuerpo del error se escribe con las opciones JSON por defecto, no con las de MVC, así que aquí se
    /// aplican a mano las mismas reglas que en el resto de la API:
    /// - Los enums van como texto en camelCase ("finalizado"), no como número.
    /// - H-09: las fechas (fechaInicio de VIAJE_EN_CURSO) siguen <c>X-Formato-Fecha</c>: UTC con "Z" o, sin el
    ///   encabezado, hora de México sin zona (por defecto saldrían siempre con "Z").
    /// </summary>
    private static object? ComoJson(object? valor) => valor switch
    {
        Enum enumeracion => JsonNamingPolicy.CamelCase.ConvertName(enumeracion.ToString()),
        DateTime fecha => FormatoFechas.SalidaUtc ? ZonaNegocio.ComoUtc(fecha) : ZonaNegocio.DeUtcALocal(fecha),
        _ => valor,
    };

    /// <summary>
    /// Escribe el problema en la respuesta. Si la respuesta ya empezó a enviarse no se puede cambiar
    /// el código de estado: devuelve false y no escribe nada.
    /// </summary>
    public static async Task<bool> EscribirAsync(HttpContext context, ProblemDetails problema, CancellationToken cancellationToken = default)
    {
        if (context.Response.HasStarted)
            return false;

        context.Response.StatusCode = problema.Status ?? StatusCodes.Status500InternalServerError;

        await context.Response.WriteAsJsonAsync(
            problema,
            options: null,
            contentType: TipoContenido,
            cancellationToken: cancellationToken);

        return true;
    }
}
