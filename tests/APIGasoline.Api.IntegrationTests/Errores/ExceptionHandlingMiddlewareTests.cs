using System.Text.Json;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Domain.Exceptions;
using APIGasoline.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Logging;

namespace APIGasoline.Api.IntegrationTests.Errores;

/// <summary>
/// Formato único de los errores: cada excepción responde su código HTTP con "detail" en español y
/// SIEMPRE con "codigo" (H-20). No usan la base de datos (no requieren Docker).
/// </summary>
public sealed class ExceptionHandlingMiddlewareTests
{
    public static TheoryData<Exception, int, string> Casos => new()
    {
        { new DomainException("regla"), 400, CodigosError.ReglaNegocio },
        { new DomainException("regla", "CODIGO_PROPIO"), 400, "CODIGO_PROPIO" },
        { new ConflictoDominioException("ya cerrado", "VIAJE_YA_CERRADO"), 409, "VIAJE_YA_CERRADO" },
        { new BadRequestException("dato"), 400, CodigosError.SolicitudNoValida },
        { new UnauthorizedException("sin sesión"), 401, CodigosError.NoAutenticado },
        { new UnauthorizedException("renovada", "SESION_YA_RENOVADA"), 401, "SESION_YA_RENOVADA" },
        { new ForbiddenException("sin permiso"), 403, CodigosError.AccesoDenegado },
        { new NotFoundException("no existe"), 404, CodigosError.NoEncontrado },
        { new ConflictException("conflicto"), 409, CodigosError.Conflicto },
        { new ReintentarMasTardeException("otra vez"), 503, CodigosError.ReintentarMasTarde },
        { new DemasiadosIntentosException(TimeSpan.FromSeconds(30)), 429, CodigosError.DemasiadasSolicitudes },
        { new AlmacenamientoException("minio"), 503, CodigosError.AlmacenamientoNoDisponible },
        { new BadHttpRequestException("grande", StatusCodes.Status413PayloadTooLarge), 413, CodigosError.ArchivoDemasiadoGrande },
        { new BadHttpRequestException("cortado", StatusCodes.Status400BadRequest), 400, CodigosError.SolicitudNoValida },
        { new BadHttpRequestException("lento", StatusCodes.Status408RequestTimeout), 408, CodigosError.SolicitudNoValida },
        { new ValueProviderException("form", new InvalidDataException("Unexpected end of Stream")), 400, CodigosError.SolicitudNoValida },
        { new ValueProviderException("form", new InvalidDataException("Multipart body length limit 16384 exceeded.")), 413, CodigosError.ArchivoDemasiadoGrande },
        { new InvalidOperationException("bug"), 500, CodigosError.ErrorInterno },
        { new OperationCanceledException(), 500, CodigosError.ErrorInterno },
    };

    [Theory]
    [MemberData(nameof(Casos))]
    public async Task Cada_excepcion_responde_su_status_con_codigo(Exception excepcion, int status, string codigo)
    {
        var (contexto, _) = await EjecutarAsync(excepcion);

        Assert.Equal(status, contexto.Response.StatusCode);
        Assert.StartsWith("application/problem+json", contexto.Response.ContentType);

        var cuerpo = Cuerpo(contexto);
        Assert.Equal(codigo, cuerpo.GetProperty("codigo").GetString());
        Assert.Equal(status, cuerpo.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(cuerpo.GetProperty("detail").GetString()));
    }

    [Fact]
    public async Task Un_conflicto_con_codigo_conserva_sus_datos()
    {
        var viajeId = Guid.NewGuid();
        var excepcion = new ConflictException("en curso", CodigosConflicto.ViajeEnCurso,
            new Dictionary<string, object?> { ["viajeId"] = viajeId, ["codigo"] = "NO_PISA" });

        var (contexto, _) = await EjecutarAsync(excepcion);
        var cuerpo = Cuerpo(contexto);

        Assert.Equal(409, contexto.Response.StatusCode);
        Assert.Equal(CodigosConflicto.ViajeEnCurso, cuerpo.GetProperty("codigo").GetString());
        Assert.Equal(viajeId, cuerpo.GetProperty("viajeId").GetGuid());
    }

    [Fact]
    public async Task El_503_de_reintento_trae_Retry_After()
    {
        var (contexto, _) = await EjecutarAsync(new ReintentarMasTardeException("otra vez"));

        Assert.Equal("2", contexto.Response.Headers.RetryAfter.ToString());
    }

    /// <summary>H-18: el cliente se desconectó; no es un error del servidor y no hay a quién responderle.</summary>
    [Fact]
    public async Task Una_cancelacion_del_cliente_no_se_registra_como_error_ni_escribe_respuesta()
    {
        using var cancelada = new CancellationTokenSource();
        await cancelada.CancelAsync();

        var (contexto, bitacora) = await EjecutarAsync(new TaskCanceledException("cancelada", new OperationCanceledException()), cancelada.Token);

        Assert.Equal(0, contexto.Response.Body.Length);
        Assert.DoesNotContain(bitacora.Niveles, nivel => nivel >= LogLevel.Warning);
    }

    [Fact]
    public async Task Un_error_cuando_la_respuesta_ya_empezo_no_intenta_reescribirla()
    {
        var contexto = Contexto(CancellationToken.None);
        var respuestaIniciada = new RespuestaIniciada();
        contexto.Features.Set<IHttpResponseFeature>(respuestaIniciada);
        var bitacora = new BitacoraEnMemoria();
        var middleware = new ExceptionHandlingMiddleware(_ => throw new NotFoundException("tarde"), bitacora);

        await middleware.InvokeAsync(contexto);

        Assert.Equal(200, respuestaIniciada.StatusCode);
        Assert.Contains(LogLevel.Warning, bitacora.Niveles);
    }

    private static async Task<(DefaultHttpContext Contexto, BitacoraEnMemoria Bitacora)> EjecutarAsync(
        Exception excepcion,
        CancellationToken abortada = default)
    {
        var contexto = Contexto(abortada);
        var bitacora = new BitacoraEnMemoria();
        var middleware = new ExceptionHandlingMiddleware(_ => throw excepcion, bitacora);

        await middleware.InvokeAsync(contexto);
        return (contexto, bitacora);
    }

    private static DefaultHttpContext Contexto(CancellationToken abortada)
    {
        var contexto = new DefaultHttpContext { RequestAborted = abortada };
        contexto.Response.Body = new MemoryStream();
        return contexto;
    }

    private static JsonElement Cuerpo(HttpContext contexto)
    {
        contexto.Response.Body.Position = 0;
        return JsonDocument.Parse(contexto.Response.Body).RootElement;
    }

    private sealed class BitacoraEnMemoria : ILogger<ExceptionHandlingMiddleware>
    {
        public List<LogLevel> Niveles { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Niveles.Add(logLevel);
    }

    /// <summary>Una respuesta cuyo encabezado ya se envió: ya no se puede cambiar el status.</summary>
    private sealed class RespuestaIniciada : IHttpResponseFeature
    {
        public int StatusCode { get; set; } = 200;
        public string? ReasonPhrase { get; set; }
        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
        public Stream Body { get; set; } = new MemoryStream();
        public bool HasStarted => true;

        public void OnStarting(Func<object, Task> callback, object state)
        {
        }

        public void OnCompleted(Func<object, Task> callback, object state)
        {
        }
    }
}
