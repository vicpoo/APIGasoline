using System.Net.Http.Json;
using System.Text.Json;
using APIGasoline.Configuration;
using APIGasoline.Infrastructure.Storage;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace APIGasoline.Api.IntegrationTests.SinDocker;

/// <summary>
/// H-09 (corto plazo): un solo formato de fechas. Entrada con zona (JSON, formulario o query) a hora
/// local; salida siempre sin zona, salvo los valores UTC (campos *Utc). Y el servidor en la zona esperada.
/// </summary>
public sealed class ContratoFechasTests
{
    private static readonly JsonSerializerOptions Json = CrearJson();

    [Fact]
    public void La_hora_local_sale_sin_zona_aunque_se_haya_creado_con_DateTime_Now()
    {
        var local = new DateTime(2026, 11, 3, 12, 30, 0, DateTimeKind.Local);

        Assert.Equal("\"2026-11-03T12:30:00\"", JsonSerializer.Serialize(local, Json));
    }

    [Fact]
    public void La_fecha_leida_de_la_BD_sale_igual()
        => Assert.Equal("\"2026-11-03T12:30:00\"", JsonSerializer.Serialize(new DateTime(2026, 11, 3, 12, 30, 0), Json));

    [Fact]
    public void Las_expiraciones_UTC_salen_con_Z()
        => Assert.Equal("\"2026-11-03T18:30:00Z\"", JsonSerializer.Serialize(new DateTime(2026, 11, 3, 18, 30, 0, DateTimeKind.Utc), Json));

    [Theory]
    [InlineData("2026-11-03T12:30:00")]
    [InlineData("2026-11-03T12:30:00-06:00")]
    [InlineData("2026-11-03T18:30:00Z")]
    public void En_JSON_las_tres_formas_quedan_en_la_misma_hora_local(string texto)
    {
        var fecha = JsonSerializer.Deserialize<DateTime>($"\"{texto}\"", Json);

        Assert.Equal(new DateTime(2026, 11, 3, 12, 30, 0), DateTime.SpecifyKind(fecha, DateTimeKind.Unspecified));
        Assert.NotEqual(DateTimeKind.Utc, fecha.Kind);
    }

    [Theory]
    [InlineData("2026-11-03T12:30:00")]
    [InlineData("2026-11-03T12:30:00-06:00")]
    [InlineData("2026-11-03T18:30:00Z")]
    public async Task En_formulario_y_query_las_tres_formas_quedan_en_la_misma_hora_local(string texto)
    {
        await using var app = await CrearAppAsync();
        var cliente = app.GetTestClient();

        var porFormulario = await cliente.PostAsync("/eco-fechas/formulario",
            new FormUrlEncodedContent([new("Fecha", texto)]));
        var porQuery = await cliente.GetAsync($"/eco-fechas/query?fecha={Uri.EscapeDataString(texto)}");

        Assert.Equal("2026-11-03T12:30:00|Local o sin zona", await porFormulario.Content.ReadAsStringAsync());
        Assert.Equal("2026-11-03T12:30:00|Local o sin zona", await porQuery.Content.ReadAsStringAsync());
    }

    [Fact]
    public void Las_pruebas_corren_en_la_zona_de_la_API()
        => Assert.True(ZonaHorariaApi.EsLaEsperada(TimeZoneInfo.Local),
            $"La zona local es {TimeZoneInfo.Local.Id}; las pruebas y la API deben correr con TZ={ZonaHorariaApi.Id}.");

    [Fact]
    public void En_produccion_otra_zona_impide_arrancar()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["AllowedHosts"] = "api.ejemplo.com" })
            .Build();

        var errores = ValidacionProduccion.Errores(configuracion, new MinioSettings { PublicEndpoint = "3.140.10.20:9000" },
            "q7Vd2N0pXc8LrT5kWm3ZsBf9Hy1JgE6aUo4RiP2tYv8Ne5KxCw0Mb7DhQz3Fl6Sj", TimeZoneInfo.Utc);

        Assert.Contains(errores, e => e.Contains("TZ=" + ZonaHorariaApi.Id));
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
            .AddApplicationPart(typeof(EcoFechasController).Assembly);

        var app = builder.Build();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }
}

/// <summary>Controlador de prueba: devuelve la fecha tal como la dejó el binder.</summary>
[ApiController]
[Route("eco-fechas")]
public sealed class EcoFechasController : ControllerBase
{
    [HttpPost("formulario")]
    public string Formulario([FromForm] FormularioFecha formulario) => Describir(formulario.Fecha);

    [HttpGet("query")]
    public string Query([FromQuery] DateTime? fecha) => Describir(fecha!.Value);

    private static string Describir(DateTime fecha)
        => $"{fecha:yyyy-MM-ddTHH:mm:ss}|{(fecha.Kind == DateTimeKind.Utc ? "UTC" : "Local o sin zona")}";

    public sealed class FormularioFecha
    {
        public DateTime Fecha { get; set; }
    }
}
