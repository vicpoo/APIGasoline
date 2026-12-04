using System.Net;
using System.Text.Json;
using APIGasoline.Api.IntegrationTests.Infraestructura;
using APIGasoline.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using static APIGasoline.Api.IntegrationTests.Infraestructura.Victimas;

namespace APIGasoline.Api.IntegrationTests;

// =====================================================================================
//  H-01 y H-05: la app reenvía la misma petición cuando la respuesta se pierde (señal débil).
//  El reintento responde 200 con el estado actual; un estado distinto responde 409 con "codigo".
// =====================================================================================

[Collection(ColeccionApi.Nombre)]
public sealed class IdempotenciaViajesTests(Escenario e)
{
    [Fact]
    public async Task Finalizar_dos_veces_con_el_mismo_cierre_responde_200_las_dos()
    {
        var viajeId = await e.ViajeAsync(e.A);
        var fin = Segundos(DateTime.Now.AddMinutes(-5));
        var cierre = new { fechaFin = fin, kilometrajeFinal = 35050m };

        var primera = await Finalizar(viajeId, cierre);
        var reintento = await Finalizar(viajeId, cierre);

        Assert.True(primera.Exito, primera.ToString());
        Assert.Equal(HttpStatusCode.OK, reintento.Status);
        Assert.Equal("finalizado", JsonDocument.Parse(reintento.Cuerpo).RootElement.GetProperty("estado").GetString());

        var guardado = await e.EnBdAsync(c => c.Viajes.SingleAsync(v => v.ViajeId == viajeId));
        Assert.Equal(EstadoViaje.Finalizado, guardado.Estado);
        Assert.Equal(35050m, guardado.KilometrajeFinal);
    }

    [Fact]
    public async Task Finalizar_un_viaje_ya_cerrado_de_otra_forma_responde_409_VIAJE_YA_CERRADO()
    {
        var viajeId = await e.ViajeAsync(e.A, EstadoVictima.Finalizado);

        var respuesta = await Finalizar(viajeId, new { fechaFin = Segundos(DateTime.Now), kilometrajeFinal = 35999m });

        Assert.Equal(HttpStatusCode.Conflict, respuesta.Status);
        var cuerpo = JsonDocument.Parse(respuesta.Cuerpo).RootElement;
        Assert.Equal("VIAJE_YA_CERRADO", cuerpo.GetProperty("codigo").GetString());
        Assert.Equal("finalizado", cuerpo.GetProperty("estado").GetString());
    }

    [Fact]
    public async Task Pausar_dos_veces_con_la_misma_fecha_deja_una_sola_pausa()
    {
        var viajeId = await e.ViajeAsync(e.A);
        var pausa = new { fecha = Segundos(DateTime.Now.AddMinutes(-20)), motivo = "Comida" };

        var primera = await e.EnviarAsync(Actor.OperadorA, HttpMethod.Post, $"/api/viajes/{viajeId}/pausar", Escenario.ComoJson(pausa));
        var reintento = await e.EnviarAsync(Actor.OperadorA, HttpMethod.Post, $"/api/viajes/{viajeId}/pausar", Escenario.ComoJson(pausa));

        Assert.True(primera.Exito, primera.ToString());
        Assert.Equal(HttpStatusCode.OK, reintento.Status);
        Assert.Equal(1, await e.EnBdAsync(c => c.ViajePausas.CountAsync(p => p.ViajeId == viajeId)));
    }

    [Fact]
    public async Task Reanudar_sin_pausa_responde_409_NO_EN_PAUSA()
    {
        var viajeId = await e.ViajeAsync(e.A);

        var respuesta = await e.EnviarAsync(Actor.OperadorA, HttpMethod.Post, $"/api/viajes/{viajeId}/reanudar",
            Escenario.ComoJson(new { fecha = Segundos(DateTime.Now.AddMinutes(-1)) }));

        Assert.Equal(HttpStatusCode.Conflict, respuesta.Status);
        Assert.Equal("NO_EN_PAUSA", JsonDocument.Parse(respuesta.Cuerpo).RootElement.GetProperty("codigo").GetString());
    }

    private Task<Respuesta> Finalizar(Guid viajeId, object cierre)
        => e.EnviarAsync(Actor.OperadorA, HttpMethod.Post, $"/api/viajes/{viajeId}/finalizar", Escenario.ComoJson(cierre));

    /// <summary>La BD guarda al segundo; sin fracciones la comparación del reintento es exacta.</summary>
    private static DateTime Segundos(DateTime fecha)
        => new(fecha.Year, fecha.Month, fecha.Day, fecha.Hour, fecha.Minute, fecha.Second, DateTimeKind.Unspecified);
}
