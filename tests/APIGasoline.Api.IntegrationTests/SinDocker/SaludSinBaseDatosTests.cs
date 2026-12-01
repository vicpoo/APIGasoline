using System.Net;
using System.Text.Json;
using APIGasoline.Api.IntegrationTests.Infraestructura;

namespace APIGasoline.Api.IntegrationTests.SinDocker;

/// <summary>H-35: /salud responde 503 si la API no alcanza su base de datos (el healthcheck de Docker lo usa).</summary>
public sealed class SaludSinBaseDatosTests(ApiSinBaseDatosFactory factory) : IClassFixture<ApiSinBaseDatosFactory>
{
    [Fact]
    public async Task Sin_base_de_datos_responde_503_degradado()
    {
        using var cliente = factory.CreateClient();

        using var respuesta = await cliente.GetAsync("/salud");
        var cuerpo = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync()).RootElement;

        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
        Assert.Equal("degradado", cuerpo.GetProperty("estado").GetString());
        Assert.Equal("sin conexión", cuerpo.GetProperty("baseDatos").GetString());
    }
}
