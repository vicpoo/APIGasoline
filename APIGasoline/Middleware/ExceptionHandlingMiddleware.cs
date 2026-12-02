using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Domain.Exceptions;
using APIGasoline.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace APIGasoline.Middleware;

/// <summary>
/// Traduce las excepciones a <see cref="RespuestaProblema"/>: cada respuesta lleva su código HTTP,
/// "detail" en español y "codigo" (el específico de la excepción o el general de su tipo).
/// </summary>
public sealed class ExceptionHandlingMiddleware
{
    private const int SegundosParaReintentar = 2;

    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex) when (EsCancelacionDelCliente(context, ex))
        {
            // H-18: el cliente cerró la conexión (timeout, cambió de pantalla, perdió la señal).
            // No es un error del servidor y no hay a quién responderle.
            _logger.LogInformation("El cliente canceló la petición {Metodo} {Ruta}.", context.Request.Method, context.Request.Path);
        }
        catch (ConflictoDominioException ex)
        {
            await EscribirAsync(context, StatusCodes.Status409Conflict, "Conflicto", ex.Message, ex.Codigo ?? CodigosError.Conflicto, ex.Datos);
        }
        catch (DomainException ex)
        {
            await EscribirAsync(context, StatusCodes.Status400BadRequest, "Regla de negocio no válida", ex.Message, ex.Codigo ?? CodigosError.ReglaNegocio);
        }
        catch (BadRequestException ex)
        {
            await EscribirAsync(context, StatusCodes.Status400BadRequest, "Solicitud no válida", ex.Message, ex.Codigo ?? CodigosError.SolicitudNoValida);
        }
        catch (UnauthorizedException ex)
        {
            await EscribirAsync(context, StatusCodes.Status401Unauthorized, "No autorizado", ex.Message, ex.Codigo ?? CodigosError.NoAutenticado);
        }
        catch (ForbiddenException ex)
        {
            await EscribirAsync(context, StatusCodes.Status403Forbidden, "Acceso denegado", ex.Message, ex.Codigo ?? CodigosError.AccesoDenegado);
        }
        catch (NotFoundException ex)
        {
            await EscribirAsync(context, StatusCodes.Status404NotFound, "Recurso no encontrado", ex.Message, ex.Codigo ?? CodigosError.NoEncontrado);
        }
        catch (ConflictException ex)
        {
            await EscribirAsync(context, StatusCodes.Status409Conflict, "Conflicto", ex.Message, ex.Codigo ?? CodigosError.Conflicto, ex.Datos);
        }
        catch (Exception ex) when (ex is ConflictoDeConcurrenciaException or DbUpdateConcurrencyException)
        {
            await EscribirAsync(context, StatusCodes.Status409Conflict, "Conflicto",
                "Otro usuario modificó este registro al mismo tiempo. Actualiza la información e inténtalo de nuevo.",
                CodigosError.ModificadoPorOtro);
        }
        catch (DbUpdateException ex) when (ViolacionUnicidad.EsDuplicado(ex, out var mensaje))
        {
            // Un dato único repetido (placas, correo...) que la validación del handler no vio:
            // con Row-Level Security pasa cuando el que ya lo tiene es de otra empresa.
            await EscribirAsync(context, StatusCodes.Status409Conflict, "Conflicto", mensaje, CodigosError.Duplicado);
        }
        catch (DemasiadosIntentosException ex)
        {
            // H-15: cuenta en pausa por contraseñas incorrectas
            if (!context.Response.HasStarted)
                context.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(ex.ReintentarEn.TotalSeconds)).ToString();

            await EscribirAsync(context, StatusCodes.Status429TooManyRequests, "Demasiadas solicitudes", ex.Message, CodigosError.DemasiadasSolicitudes);
        }
        catch (ReintentarMasTardeException ex)
        {
            _logger.LogWarning(ex, "Operación que chocó con otra simultánea; se pidió reintentar.");
            await EscribirReintentarAsync(context, ex.Message);
        }
        catch (Exception ex) when (Interbloqueo.Es(ex))
        {
            // N001: SQL Server eligió esta petición como víctima de un interbloqueo y la deshizo.
            // No hay nada mal en los datos: 503 + Retry-After para que el cliente la repita
            // (la app lo trata como error temporal; un 500 o un 409 no eran correctos).
            _logger.LogWarning(ex, "Interbloqueo de SQL Server (1205); se pidió reintentar.");
            await EscribirReintentarAsync(context, "La operación chocó con otra al mismo tiempo. Vuelve a intentarlo en unos segundos.");
        }
        catch (AlmacenamientoException ex)
        {
            _logger.LogError(ex, "Falla del almacenamiento de archivos.");
            await EscribirAsync(context, StatusCodes.Status503ServiceUnavailable, "Almacenamiento no disponible", ex.Message, CodigosError.AlmacenamientoNoDisponible);
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            await EscribirDemasiadoGrandeAsync(context);
        }
        catch (BadHttpRequestException ex)
        {
            // H-20: cuerpo mal formado, cortado o que tardó demasiado (400, 408...). Lo decide Kestrel,
            // no es un error del servidor.
            _logger.LogInformation(ex, "Solicitud mal formada ({Status}).", ex.StatusCode);
            await EscribirAsync(context, ex.StatusCode, "Solicitud no válida",
                "El cuerpo de la solicitud no tiene un formato válido o llegó incompleto.", CodigosError.SolicitudNoValida);
        }
        catch (Exception ex) when (EsFormularioMalFormado(ex, out var excedeLimite))
        {
            // H-20: un multipart roto (límites, separadores o fin inesperado) no es un 500
            if (excedeLimite)
            {
                await EscribirDemasiadoGrandeAsync(context);
            }
            else
            {
                _logger.LogInformation(ex, "Formulario multipart mal formado.");
                await EscribirAsync(context, StatusCodes.Status400BadRequest, "Solicitud no válida",
                    "El formulario enviado no tiene un formato válido o llegó incompleto.", CodigosError.SolicitudNoValida);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error no controlado.");
            await EscribirAsync(context, StatusCodes.Status500InternalServerError, "Error interno", "Ocurrió un error inesperado.", CodigosError.ErrorInterno);
        }
    }

    private async Task EscribirAsync(
        HttpContext context,
        int status,
        string titulo,
        string detalle,
        string codigo,
        IReadOnlyDictionary<string, object?>? datos = null)
    {
        var problema = RespuestaProblema.Crear(status, titulo, detalle, codigo, datos);

        if (!await RespuestaProblema.EscribirAsync(context, problema))
        {
            // La respuesta ya se estaba enviando: no se puede cambiar el código. Solo queda registrarlo.
            _logger.LogWarning("No se pudo responder {Status} {Codigo}: la respuesta ya había comenzado.", status, codigo);
        }
    }

    /// <summary>503 temporal con Retry-After: la misma petición funcionará si se repite.</summary>
    private Task EscribirReintentarAsync(HttpContext context, string detalle)
    {
        if (!context.Response.HasStarted)
            context.Response.Headers.RetryAfter = SegundosParaReintentar.ToString();

        return EscribirAsync(context, StatusCodes.Status503ServiceUnavailable, "Intenta de nuevo", detalle, CodigosError.ReintentarMasTarde);
    }

    private Task EscribirDemasiadoGrandeAsync(HttpContext context)
        => EscribirAsync(context, StatusCodes.Status413PayloadTooLarge, "Archivo demasiado grande",
            "El cuerpo de la solicitud excede el tamaño permitido.", CodigosError.ArchivoDemasiadoGrande);

    /// <summary>
    /// La petición se canceló porque el cliente se desconectó (no por un timeout interno del servidor):
    /// la excepción es una cancelación (o la envuelve) y el token de la petición ya está cancelado.
    /// </summary>
    internal static bool EsCancelacionDelCliente(HttpContext context, Exception ex)
    {
        if (!context.RequestAborted.IsCancellationRequested)
            return false;

        for (var actual = ex; actual is not null; actual = actual.InnerException)
        {
            if (actual is OperationCanceledException)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Errores al leer un formulario multipart: el lector lanza InvalidDataException o IOException y MVC
    /// la envuelve en ValueProviderException. <paramref name="excedeLimite"/> indica si fue por tamaño.
    /// </summary>
    internal static bool EsFormularioMalFormado(Exception ex, out bool excedeLimite)
    {
        excedeLimite = false;

        var causa = ex is ValueProviderException { InnerException: { } interna } ? interna : ex;

        if (causa is not InvalidDataException && ex is not ValueProviderException)
            return false;

        excedeLimite = causa.Message.Contains("limit", StringComparison.OrdinalIgnoreCase)
                       && causa.Message.Contains("exceeded", StringComparison.OrdinalIgnoreCase);
        return true;
    }
}
