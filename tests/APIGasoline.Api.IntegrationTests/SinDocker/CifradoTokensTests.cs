using APIGasoline.Api.IntegrationTests.Infraestructura;
using APIGasoline.Application.Common.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace APIGasoline.Api.IntegrationTests.SinDocker;

/// <summary>
/// H-02: el refresh vigente se guarda cifrado con Data Protection, tal como lo registra la API.
/// Corre sin base de datos ni Docker.
/// </summary>
public sealed class CifradoTokensTests(ApiSinBaseDatosFactory factory) : IClassFixture<ApiSinBaseDatosFactory>
{
    private readonly ICifradoTokens _cifrado = factory.Services.GetRequiredService<ICifradoTokens>();

    [Fact]
    public void Cifra_sin_dejar_el_token_en_claro_y_lo_recupera()
    {
        const string token = "token-de-prueba-0123456789-abcdefghijklmnopqrstuvwxyz";

        var cifrado = _cifrado.Cifrar(token);

        Assert.DoesNotContain(token, cifrado);
        Assert.True(cifrado.Length <= Domain.Entities.SesionUsuario.TokenCifradoMaxLength, $"{cifrado.Length} caracteres");
        Assert.Equal(token, _cifrado.Descifrar(cifrado));
    }

    [Fact]
    public void Un_texto_alterado_no_se_descifra()
    {
        var cifrado = _cifrado.Cifrar("token-de-prueba");
        var alterado = cifrado[..^2] + (cifrado[^2] == 'A' ? "B" : "A") + cifrado[^1];

        Assert.Null(_cifrado.Descifrar(alterado));
        Assert.Null(_cifrado.Descifrar("no-es-un-texto-cifrado"));
    }
}
