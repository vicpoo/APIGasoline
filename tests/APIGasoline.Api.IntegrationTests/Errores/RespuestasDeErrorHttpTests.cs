using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using APIGasoline.Api.IntegrationTests.Infraestructura;
using APIGasoline.Application.Common.Exceptions;

namespace APIGasoline.Api.IntegrationTests.Errores;

/// <summary>
/// H-19: el 400 de la validación automática y el 401 de la autorización salen con el mismo formato que
/// los demás errores ("detail" en español y "codigo"). La API corre sin base de datos: estas peticiones
/// se responden antes de llegar a un handler.
/// </summary>
public sealed class RespuestasDeErrorHttpTests : IClassFixture<ApiSinBaseDatosFactory>
{
    private readonly HttpClient _cliente;

    public RespuestasDeErrorHttpTests(ApiSinBaseDatosFactory factory)
    {
        _cliente = factory.CreateClient();
    }

    [Fact]
    public async Task Campos_obligatorios_faltantes_responden_VALIDACION_en_espanol_con_nombres_del_JSON()
    {
        using var respuesta = await _cliente.PostAsJsonAsync("/api/auth/login", new { });
        var cuerpo = await ProblemaAsync(respuesta);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal(CodigosError.Validacion, cuerpo.GetProperty("codigo").GetString());
        Assert.Contains("es obligatorio", cuerpo.GetProperty("detail").GetString());

        var errores = cuerpo.GetProperty("errors");
        Assert.True(errores.TryGetProperty("email", out _), errores.ToString());
        Assert.True(errores.TryGetProperty("password", out _), errores.ToString());
    }

    [Fact]
    public async Task Un_correo_mal_escrito_explica_el_campo_en_espanol()
    {
        using var respuesta = await _cliente.PostAsJsonAsync("/api/auth/login", new { email = "no-es-correo", password = "x" });
        var cuerpo = await ProblemaAsync(respuesta);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("El campo 'email' no es un correo electrónico válido.", cuerpo.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Un_JSON_mal_formado_responde_VALIDACION_sin_el_mensaje_en_ingles_de_NET()
    {
        using var contenido = new StringContent("{\"email\": ", Encoding.UTF8, "application/json");
        using var respuesta = await _cliente.PostAsync("/api/auth/login", contenido);
        var cuerpo = await ProblemaAsync(respuesta);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal(CodigosError.Validacion, cuerpo.GetProperty("codigo").GetString());
        Assert.Equal("El campo 'email' tiene un valor con formato o tipo no válido.", cuerpo.GetProperty("detail").GetString());
        Assert.DoesNotContain("JSON value", cuerpo.ToString());
        Assert.DoesNotContain("is required", cuerpo.ToString());
    }

    [Fact]
    public async Task Un_tipo_o_enum_desconocido_dice_que_campo_tiene_el_formato_mal()
    {
        using var contenido = new StringContent("{\"email\":\"a@b.com\",\"password\":\"x\",\"plataforma\":\"nokia\"}", Encoding.UTF8, "application/json");
        using var respuesta = await _cliente.PostAsync("/api/auth/login", contenido);
        var cuerpo = await ProblemaAsync(respuesta);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("El campo 'plataforma' tiene un valor con formato o tipo no válido.", cuerpo.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Sin_token_responde_401_NO_AUTENTICADO()
    {
        using var respuesta = await _cliente.GetAsync("/api/auth/perfil");
        var cuerpo = await ProblemaAsync(respuesta);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Equal(CodigosError.NoAutenticado, cuerpo.GetProperty("codigo").GetString());
    }

    private static async Task<JsonElement> ProblemaAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        return JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync()).RootElement;
    }
}
