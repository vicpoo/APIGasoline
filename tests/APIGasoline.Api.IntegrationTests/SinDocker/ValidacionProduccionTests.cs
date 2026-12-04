using APIGasoline.Configuration;
using APIGasoline.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;

namespace APIGasoline.Api.IntegrationTests.SinDocker;

/// <summary>
/// H-11: en producción la API no arranca con la llave JWT de ejemplo, MinIO en "auto", AllowedHosts "*"
/// ni con una contraseña de administrador que no cumpla la política.
/// </summary>
public sealed class ValidacionProduccionTests
{
    private const string LlaveBuena = "q7Vd2N0pXc8LrT5kWm3ZsBf9Hy1JgE6aUo4RiP2tYv8Ne5KxCw0Mb7DhQz3Fl6Sj";

    [Fact]
    public void Una_configuracion_correcta_no_tiene_errores()
        => Assert.Empty(ValidacionProduccion.Errores(Configuracion(), Minio("3.140.10.20:9000"), LlaveBuena));

    [Theory]
    [InlineData("cambia_esto_por_una_llave_de_al_menos_32_caracteres")] // la de .env.production.example
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("abcabcabcabcabcabcabcabcabcabcabcabc")]
    [InlineData("corta")]
    [InlineData("")]
    public void La_llave_JWT_de_ejemplo_corta_o_predecible_no_se_acepta(string llave)
        => Assert.NotNull(ValidacionProduccion.ProblemaJwt(llave));

    [Fact]
    public void Una_llave_generada_con_openssl_se_acepta()
        => Assert.Null(ValidacionProduccion.ProblemaJwt(Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48))));

    [Theory]
    [InlineData("auto")]
    [InlineData("AUTO")]
    [InlineData("")]
    public void MinIO_en_auto_o_vacio_no_se_acepta(string endpoint)
    {
        var errores = ValidacionProduccion.Errores(Configuracion(), Minio(endpoint), LlaveBuena);

        Assert.Contains(errores, e => e.Contains("Minio:PublicEndpoint"));
    }

    [Theory]
    [InlineData("*")]
    [InlineData("3.140.10.20;*")]
    [InlineData("")]
    public void AllowedHosts_abierto_no_se_acepta(string hosts)
    {
        var errores = ValidacionProduccion.Errores(Configuracion(hosts: hosts), Minio("3.140.10.20:9000"), LlaveBuena);

        Assert.Contains(errores, e => e.Contains("AllowedHosts"));
    }

    [Theory]
    [InlineData("cambia_esta_password")] // la de .env.production.example
    [InlineData("soloLetras")]
    [InlineData("corta1")]
    public void La_contrasena_del_administrador_debe_cumplir_la_politica(string password)
    {
        var errores = ValidacionProduccion.Errores(Configuracion(adminPassword: password), Minio("3.140.10.20:9000"), LlaveBuena);

        Assert.Contains(errores, e => e.Contains("ADMIN_PASSWORD"));
    }

    [Fact]
    public void Sin_contrasena_de_administrador_no_se_revisa()
        => Assert.Empty(ValidacionProduccion.Errores(Configuracion(adminPassword: ""), Minio("3.140.10.20:9000"), LlaveBuena));

    [Fact]
    public void Todos_los_problemas_se_reportan_juntos()
    {
        var errores = ValidacionProduccion.Errores(
            Configuracion(hosts: "*", adminPassword: "cambia_esta_password"),
            Minio("auto"),
            "cambia_esto_por_una_llave_de_al_menos_32_caracteres");

        Assert.Equal(4, errores.Count);
    }

    private static IConfiguration Configuracion(string hosts = "3.140.10.20;localhost", string adminPassword = "Administrador#2026")
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AllowedHosts"] = hosts,
                ["Seguridad:AdminPassword"] = adminPassword,
            })
            .Build();

    private static MinioSettings Minio(string publicEndpoint) => new() { Endpoint = "minio:9000", PublicEndpoint = publicEndpoint };
}
