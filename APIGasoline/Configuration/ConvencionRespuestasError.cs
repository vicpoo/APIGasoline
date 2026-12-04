using APIGasoline.Contracts.Comun;
using APIGasoline.Middleware;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.RateLimiting;

namespace APIGasoline.Configuration;

/// <summary>
/// H-22: cada endpoint declara en OpenAPI los errores que puede responder, con la forma de
/// <see cref="ProblemaApi"/> (incluye "codigo"). Antes solo 2 de 141 endpoints declaraban algo.
/// Reglas:
/// - 500 en todos; 400 si recibe parámetros o cuerpo (validación).
/// - 401 y 403 si exige autenticación (no tiene [AllowAnonymous]).
/// - 404 si la ruta lleva un id ("{...}").
/// - 409 en POST, PUT, PATCH y DELETE (conflictos de negocio y de concurrencia).
/// - 429 si tiene límite de peticiones.
/// Un endpoint que ya declare un código con [ProducesResponseType] conserva el suyo.
/// </summary>
public sealed class ConvencionRespuestasError : IApplicationModelConvention
{
    private static readonly string[] MetodosQueEscriben = ["POST", "PUT", "PATCH", "DELETE"];

    public void Apply(ApplicationModel application)
    {
        foreach (var controlador in application.Controllers)
        {
            foreach (var accion in controlador.Actions)
            {
                foreach (var codigo in Codigos(controlador, accion))
                {
                    if (!YaDeclarado(accion, codigo))
                        accion.Filters.Add(new ProducesResponseTypeAttribute(typeof(ProblemaApi), codigo, RespuestaProblema.TipoContenido));
                }
            }
        }
    }

    /// <summary>Los códigos de error que declara la acción (pública para probarla).</summary>
    public static IEnumerable<int> Codigos(ControllerModel controlador, ActionModel accion)
    {
        yield return StatusCodes.Status500InternalServerError;

        if (accion.Parameters.Count > 0)
            yield return StatusCodes.Status400BadRequest;

        if (ExigeAutenticacion(controlador, accion))
        {
            yield return StatusCodes.Status401Unauthorized;
            yield return StatusCodes.Status403Forbidden;
        }

        var ruta = string.Join("/", accion.Selectors.Select(s => s.AttributeRouteModel?.Template)
            .Concat(controlador.Selectors.Select(s => s.AttributeRouteModel?.Template)));
        if (ruta.Contains('{'))
            yield return StatusCodes.Status404NotFound;

        var metodos = accion.Attributes.OfType<IActionHttpMethodProvider>().SelectMany(m => m.HttpMethods);
        if (metodos.Any(m => MetodosQueEscriben.Contains(m, StringComparer.OrdinalIgnoreCase)))
            yield return StatusCodes.Status409Conflict;

        if (accion.Attributes.OfType<EnableRateLimitingAttribute>().Any()
            || controlador.Attributes.OfType<EnableRateLimitingAttribute>().Any())
        {
            yield return StatusCodes.Status429TooManyRequests;
        }
    }

    private static bool ExigeAutenticacion(ControllerModel controlador, ActionModel accion)
    {
        if (accion.Attributes.OfType<IAllowAnonymous>().Any() || controlador.Attributes.OfType<IAllowAnonymous>().Any())
            return false;

        return accion.Attributes.OfType<IAuthorizeData>().Any() || controlador.Attributes.OfType<IAuthorizeData>().Any();
    }

    private static bool YaDeclarado(ActionModel accion, int codigo)
        => accion.Attributes.OfType<IApiResponseMetadataProvider>().Any(a => a.StatusCode == codigo)
           || accion.Filters.OfType<IApiResponseMetadataProvider>().Any(a => a.StatusCode == codigo);
}
