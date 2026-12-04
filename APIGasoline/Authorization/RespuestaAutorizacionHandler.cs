using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Middleware;

namespace APIGasoline.Authorization;

/// <summary>
/// Responde 401 / 403 con el mismo formato ProblemDetails que el resto de la API
/// (y en el 403 dice QUÉ privilegio falta, útil para la app y para Postman).
/// </summary>
public sealed class RespuestaAutorizacionHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _porDefecto = new();

    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Challenged)
        {
            // Deja que JwtBearer agregue el encabezado WWW-Authenticate y luego escribe el cuerpo
            await context.ChallengeAsync();

            await RespuestaProblema.EscribirAsync(context, RespuestaProblema.Crear(
                StatusCodes.Status401Unauthorized,
                "No autorizado",
                "Debes iniciar sesión (encabezado Authorization: Bearer <token>).",
                CodigosError.NoAutenticado));

            return;
        }

        if (authorizeResult.Forbidden)
        {
            var motivo = authorizeResult.AuthorizationFailure?.FailureReasons
                .Select(r => r.Message)
                .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                ?? "Tu perfil no tiene permiso para realizar esta acción.";

            await RespuestaProblema.EscribirAsync(context, RespuestaProblema.Crear(
                StatusCodes.Status403Forbidden,
                "Acceso denegado",
                motivo,
                CodigosError.AccesoDenegado));

            return;
        }

        await _porDefecto.HandleAsync(next, context, policy, authorizeResult);
    }
}
