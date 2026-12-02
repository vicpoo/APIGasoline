using APIGasoline.Api.IntegrationTests.Infraestructura;
using APIGasoline.Contracts.Comun;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.Extensions.DependencyInjection;

namespace APIGasoline.Api.IntegrationTests.SinDocker;

/// <summary>H-22: cada endpoint de la API declara sus errores con la forma ProblemaApi (con "codigo").</summary>
public sealed class OpenApiErroresTests(ApiSinBaseDatosFactory factory) : IClassFixture<ApiSinBaseDatosFactory>
{
    private IReadOnlyList<ApiDescription> Endpoints()
        => factory.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>()
            .ApiDescriptionGroups.Items.SelectMany(g => g.Items)
            .Where(d => d.ActionDescriptor.DisplayName?.StartsWith("APIGasoline.Controllers.") == true)
            .ToList();

    private static string? Ruta(ApiDescription d) => d.RelativePath?.ToLowerInvariant();

    [Fact]
    public void Todos_los_endpoints_declaran_el_500_con_ProblemaApi()
    {
        var endpoints = Endpoints();

        Assert.True(endpoints.Count > 100, $"Se esperaban los ~140 endpoints y hay {endpoints.Count}.");
        Assert.All(endpoints, d => Assert.Contains(d.SupportedResponseTypes, r => r.StatusCode == 500 && r.Type == typeof(ProblemaApi)));
    }

    [Fact]
    public void Los_endpoints_protegidos_declaran_401_y_403()
    {
        var protegido = Assert.Single(Endpoints(), d => Ruta(d) == "api/carros/{carroid}" && d.HttpMethod == "PUT");

        Assert.Contains(protegido.SupportedResponseTypes, r => r.StatusCode == 401);
        Assert.Contains(protegido.SupportedResponseTypes, r => r.StatusCode == 403);
        Assert.Contains(protegido.SupportedResponseTypes, r => r.StatusCode == 404);
        Assert.Contains(protegido.SupportedResponseTypes, r => r.StatusCode == 409);
        Assert.Contains(protegido.SupportedResponseTypes, r => r.StatusCode == 400);
    }

    [Fact]
    public void El_login_es_anonimo_y_declara_el_limite_de_peticiones()
    {
        var login = Assert.Single(Endpoints(), d => Ruta(d) == "api/auth/login");

        Assert.DoesNotContain(login.SupportedResponseTypes, r => r.StatusCode == 403);
        Assert.Contains(login.SupportedResponseTypes, r => r.StatusCode == 429);
    }

    [Fact]
    public void Ningun_codigo_aparece_dos_veces()
    {
        Assert.All(Endpoints(), d => Assert.Equal(
            d.SupportedResponseTypes.Count,
            d.SupportedResponseTypes.Select(r => r.StatusCode).Distinct().Count()));
    }

    [Fact]
    public async Task El_documento_OpenAPI_trae_el_esquema_del_error_y_los_comentarios()
    {
        using var desarrollo = factory.WithWebHostBuilder(b => b.UseEnvironment("Development").UseSetting("Push:Proveedor", "NoOp"));
        using var cliente = desarrollo.CreateClient();

        var documento = await cliente.GetStringAsync("/openapi/v1.json");

        Assert.Contains("\"ProblemaApi\"", documento);
        Assert.Contains("\"codigo\"", documento);
        Assert.Contains("application/problem+json", documento);
        // Comentario /// de ProblemaApi.Codigo (GenerateDocumentationFile)
        Assert.Contains("Código estable para que el cliente", documento);
    }

    /// <summary>
    /// Los controladores de prueba (EcoFechasController) no deben colarse en la API real: CoberturaEndpointsTests
    /// exige una prueba por endpoint.
    /// </summary>
    [Fact]
    public void Los_controladores_de_prueba_no_se_registran_en_la_API()
        => Assert.DoesNotContain(
            factory.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>().ApiDescriptionGroups.Items.SelectMany(g => g.Items),
            d => d.RelativePath?.StartsWith("eco-fechas") == true);
}
