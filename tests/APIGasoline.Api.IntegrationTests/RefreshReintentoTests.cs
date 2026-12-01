using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using APIGasoline.Api.IntegrationTests.Infraestructura;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static APIGasoline.Api.IntegrationTests.Infraestructura.Victimas;

namespace APIGasoline.Api.IntegrationTests;

// =====================================================================================
//  H-02: si la respuesta de /auth/refresh se pierde, el celular repite la petición con el token
//  anterior. Dentro de la gracia la API entrega OTRA VEZ el refresh vigente en lugar de cerrar la sesión.
// =====================================================================================

[Collection(ColeccionApi.Nombre)]
public sealed class RefreshReintentoTests(Escenario e)
{
    [Fact]
    public async Task Repetir_el_refresh_con_el_token_anterior_devuelve_el_mismo_token_vigente()
    {
        using var cliente = e.Factory.CreateClient();
        var email = await UsuarioPropioAsync();

        var login = await EnviarAsync(cliente, "/api/auth/login", new { email, password = PasswordVictima });
        var r1 = Campo(login, "refreshToken");

        var primera = await EnviarAsync(cliente, "/api/auth/refresh", new { refreshToken = r1 });  // la respuesta "se pierde"
        var reintento = await EnviarAsync(cliente, "/api/auth/refresh", new { refreshToken = r1 });

        Assert.Equal(HttpStatusCode.OK, primera.Status);
        Assert.Equal(HttpStatusCode.OK, reintento.Status);
        Assert.Equal(Campo(primera, "refreshToken"), Campo(reintento, "refreshToken"));

        // La sesión sigue viva y el token entregado sirve para la siguiente renovación
        var siguiente = await EnviarAsync(cliente, "/api/auth/refresh", new { refreshToken = Campo(reintento, "refreshToken") });
        Assert.Equal(HttpStatusCode.OK, siguiente.Status);

        var sesion = await e.EnBdAsync(c => c.Sesiones.SingleAsync(s => s.SesionUsuarioId == Guid.Parse(Campo(login, "sesionId"))));
        Assert.False(sesion.EstaRevocada);
        Assert.NotNull(sesion.TokenCifrado);
        Assert.DoesNotContain(Campo(siguiente, "refreshToken"), sesion.TokenCifrado); // nunca en claro
    }

    [Fact]
    public async Task Un_refresh_desconocido_responde_401_SESION_INVALIDA()
    {
        using var cliente = e.Factory.CreateClient();

        var respuesta = await EnviarAsync(cliente, "/api/auth/refresh", new { refreshToken = new string('x', 64) });

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.Status);
        Assert.Equal("SESION_INVALIDA", Campo(respuesta, "codigo"));
    }

    /// <summary>Usuario propio en la empresa A: los logins de esta prueba no cierran las sesiones del escenario.</summary>
    private Task<string> UsuarioPropioAsync()
        => e.EnBdAsync(async (c, servicios) =>
        {
            var email = $"{Unico("refresh.")}@pruebas.local".ToLowerInvariant();
            var hash = servicios.GetRequiredService<IPasswordHasher>().Hash(PasswordVictima);
            var usuario = Usuario.Crear(email, hash, empresaId: e.A.EmpresaId);
            c.Usuarios.Add(usuario);
            c.Empleados.Add(Empleado.Crear(e.A.EmpresaId, usuario.UsuarioId, "Empleado de la prueba de refresh"));

            await c.SaveChangesAsync();
            return email;
        });

    private static string Campo(Respuesta respuesta, string nombre)
        => JsonDocument.Parse(respuesta.Cuerpo).RootElement.GetProperty(nombre).ToString();

    private static async Task<Respuesta> EnviarAsync(HttpClient cliente, string url, object cuerpo)
    {
        using var respuesta = await cliente.PostAsJsonAsync(url, cuerpo);
        return new Respuesta(respuesta.StatusCode, await respuesta.Content.ReadAsStringAsync());
    }
}
