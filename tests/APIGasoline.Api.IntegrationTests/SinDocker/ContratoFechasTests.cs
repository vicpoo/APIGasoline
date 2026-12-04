using System.Net.Http.Json;
using System.Text.Json;
using APIGasoline.Application.Features.Auth.DTOs;
using APIGasoline.Configuration;
using APIGasoline.Middleware;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace APIGasoline.Api.IntegrationTests.SinDocker;

/// <summary>
/// H-09: la API trabaja en UTC.
/// - Entrada (JSON, formulario, query): con zona se respeta; sin zona es hora de México. Todo queda en UTC.
/// - Salida: con "X-Formato-Fecha: utc", UTC con "Z"; sin el encabezado, hora de México sin zona (formato
///   anterior, para las versiones de la app que leen la hora del texto). Los campos *Utc siempre con "Z".
/// </summary>
public sealed class ContratoFechasTests
{
    private static readonly JsonSerializerOptions Json = CrearJson();
    private static readonly DateTime MedioDiaMexicoEnUtc = new(2026, 11, 3, 18, 30, 0, DateTimeKind.Utc);

    [Fact]
    public void Sin_encabezado_la_salida_es_hora_de_Mexico_sin_zona()
        => Assert.Equal("\"2026-11-03T12:30:00\"", Serializar(MedioDiaMexicoEnUtc, salidaUtc: false));

    [Fact]
    public void Con_encabezado_la_salida_es_UTC_con_Z()
        => Assert.Equal("\"2026-11-03T18:30:00Z\"", Serializar(MedioDiaMexicoEnUtc, salidaUtc: true));

    [Fact]
    public void Una_fecha_leida_de_la_BD_sin_Kind_se_trata_como_UTC()
        => Assert.Equal("\"2026-11-03T12:30:00\"", Serializar(new DateTime(2026, 11, 3, 18, 30, 0), salidaUtc: false));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Las_expiraciones_de_los_tokens_siempre_salen_en_UTC_con_Z(bool salidaUtc)
    {
        var tokens = new SesionTokensDto("jwt", "Bearer", MedioDiaMexicoEnUtc, "refresh", MedioDiaMexicoEnUtc.AddDays(30), Guid.Empty, "v1");

        var texto = Serializar(tokens, salidaUtc);

        Assert.Contains("\"ExpiraEnUtc\":\"2026-11-03T18:30:00Z\"", texto);
        Assert.Contains("\"RefreshExpiraEnUtc\":\"2026-12-03T18:30:00Z\"", texto);
    }

    [Theory]
    [InlineData(false, "2026-11-03T12:30:00")]
    [InlineData(true, "2026-11-03T18:30:00Z")]
    public void Las_fechas_de_un_error_siguen_el_mismo_formato(bool salidaUtc, string esperado)
    {
        // Los errores se escriben con las opciones JSON por defecto (no las de MVC): RespuestaProblema
        // convierte las fechas a mano (fechaInicio de VIAJE_EN_CURSO)
        var anterior = FormatoFechas.SalidaUtc;
        FormatoFechas.SalidaUtc = salidaUtc;
        try
        {
            var problema = RespuestaProblema.Crear(409, "Conflicto", "Viaje en curso", "VIAJE_EN_CURSO",
                new Dictionary<string, object?> { ["fechaInicio"] = MedioDiaMexicoEnUtc });

            var cuerpo = JsonSerializer.SerializeToElement(problema, new JsonSerializerOptions(JsonSerializerDefaults.Web));

            Assert.Equal(esperado, cuerpo.GetProperty("fechaInicio").GetString());
        }
        finally
        {
            FormatoFechas.SalidaUtc = anterior;
        }
    }

    [Theory]
    [InlineData("2026-11-03T12:30:00")]
    [InlineData("2026-11-03T12:30:00-06:00")]
    [InlineData("2026-11-03T18:30:00Z")]
    public void En_JSON_las_tres_formas_quedan_en_el_mismo_instante_UTC(string texto)
    {
        var fecha = JsonSerializer.Deserialize<DateTime>($"\"{texto}\"", Json);

        Assert.Equal(MedioDiaMexicoEnUtc, fecha);
        Assert.Equal(DateTimeKind.Utc, fecha.Kind);
    }

    [Theory]
    [InlineData("2026-11-03T12:30:00")]
    [InlineData("2026-11-03T12:30:00-06:00")]
    [InlineData("2026-11-03T18:30:00Z")]
    public async Task En_formulario_y_query_las_tres_formas_quedan_en_el_mismo_instante_UTC(string texto)
    {
        await using var app = await CrearAppAsync();
        var cliente = app.GetTestClient();

        var porFormulario = await cliente.PostAsync("/eco-fechas/formulario",
            new FormUrlEncodedContent([new("Fecha", texto)]));
        var porQuery = await cliente.GetAsync($"/eco-fechas/query?fecha={Uri.EscapeDataString(texto)}");

        Assert.Equal("2026-11-03T18:30:00|UTC", await porFormulario.Content.ReadAsStringAsync());
        Assert.Equal("2026-11-03T18:30:00|UTC", await porQuery.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Una_fecha_sin_hora_en_el_query_es_la_medianoche_de_Mexico()
    {
        await using var app = await CrearAppAsync();

        var respuesta = await app.GetTestClient().GetAsync("/eco-fechas/query?fecha=2026-11-01");

        Assert.Equal("2026-11-01T06:00:00|UTC", await respuesta.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(null, "2026-11-03T12:30:00")]
    [InlineData("utc", "2026-11-03T18:30:00Z")]
    [InlineData("UTC", "2026-11-03T18:30:00Z")]
    [InlineData("otro", "2026-11-03T12:30:00")]
    public async Task El_encabezado_X_Formato_Fecha_decide_la_salida(string? encabezado, string esperado)
    {
        await using var app = await CrearAppAsync();
        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/eco-fechas/json");
        if (encabezado is not null)
            peticion.Headers.Add(ConfiguracionFechas.EncabezadoFormato, encabezado);

        var respuesta = await app.GetTestClient().SendAsync(peticion);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(esperado, cuerpo.GetProperty("fecha").GetString());
        Assert.Contains(ConfiguracionFechas.EncabezadoFormato, respuesta.Headers.Vary);
    }

    private static string Serializar<T>(T valor, bool salidaUtc)
    {
        var anterior = FormatoFechas.SalidaUtc;
        FormatoFechas.SalidaUtc = salidaUtc;
        try
        {
            return JsonSerializer.Serialize(valor, Json);
        }
        finally
        {
            FormatoFechas.SalidaUtc = anterior;
        }
    }

    private static JsonSerializerOptions CrearJson()
    {
        var opciones = new JsonSerializerOptions();
        ConfiguracionFechas.ConfigurarJson(opciones);
        return opciones;
    }

    private static async Task<WebApplication> CrearAppAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers(ConfiguracionFechas.ConfigurarMvc)
            .AddJsonOptions(opciones => ConfiguracionFechas.ConfigurarJson(opciones.JsonSerializerOptions))
            .AddApplicationPart(typeof(EcoFechasController).Assembly);

        var app = builder.Build();
        app.UsarFormatoFechas();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }
}

/// <summary>Controlador de prueba: devuelve la fecha tal como la dejó el binder, o una fecha fija en JSON.</summary>
[ApiController]
[Route("eco-fechas")]
public sealed class EcoFechasController : ControllerBase
{
    [HttpPost("formulario")]
    public string Formulario([FromForm] FormularioFecha formulario) => Describir(formulario.Fecha);

    [HttpGet("query")]
    public string Query([FromQuery] DateTime? fecha) => Describir(fecha!.Value);

    [HttpGet("json")]
    public object Json() => new { Fecha = new DateTime(2026, 11, 3, 18, 30, 0, DateTimeKind.Utc) };

    private static string Describir(DateTime fecha)
        => $"{fecha:yyyy-MM-ddTHH:mm:ss}|{(fecha.Kind == DateTimeKind.Utc ? "UTC" : "Local o sin zona")}";

    public sealed class FormularioFecha
    {
        public DateTime Fecha { get; set; }
    }
}
