using System.Text.Json;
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
    /// Los enums van como texto en camelCase ("finalizado"), igual que en el resto de la API: el cuerpo del
    /// error se escribe con las opciones JSON por defecto, que los mandarían como número.
    /// </summary>
    private static object? ComoJson(object? valor)
        => valor is Enum enumeracion ? JsonNamingPolicy.CamelCase.ConvertName(enumeracion.ToString()) : valor;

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
