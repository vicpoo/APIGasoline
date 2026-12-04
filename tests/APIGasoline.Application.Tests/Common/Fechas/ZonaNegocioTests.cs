using APIGasoline.Application.Common.Fechas;

namespace APIGasoline.Application.Tests.Common.Fechas;

/// <summary>
/// H-09: la API trabaja en UTC y solo usa la hora de México en los bordes. Estas pruebas no dependen de la
/// zona de la máquina donde corren (salvo la de Kind = Local, que se compara contra la propia conversión).
/// </summary>
public class ZonaNegocioTests
{
    [Fact]
    public void Mexico_es_UTC_menos_6_todo_el_anio()
    {
        // Sin horario de verano desde octubre de 2022: enero y julio con el mismo offset
        Assert.Equal(TimeSpan.FromHours(-6), ZonaNegocio.Zona.GetUtcOffset(new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(TimeSpan.FromHours(-6), ZonaNegocio.Zona.GetUtcOffset(new DateTime(2026, 7, 15, 12, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public void De_UTC_a_local_resta_6_horas_y_queda_sin_zona()
    {
        var local = ZonaNegocio.DeUtcALocal(new DateTime(2026, 11, 3, 18, 30, 0, DateTimeKind.Utc));

        Assert.Equal(new DateTime(2026, 11, 3, 12, 30, 0), local);
        Assert.Equal(DateTimeKind.Unspecified, local.Kind);
    }

    [Fact]
    public void Una_fecha_sin_zona_de_la_BD_se_toma_como_UTC()
        => Assert.Equal(new DateTime(2026, 11, 3, 12, 30, 0), ZonaNegocio.DeUtcALocal(new DateTime(2026, 11, 3, 18, 30, 0)));

    [Fact]
    public void Una_fecha_sin_zona_del_cliente_se_toma_como_hora_de_Mexico()
    {
        var utc = ZonaNegocio.DeLocalAUtc(new DateTime(2026, 11, 3, 12, 30, 0));

        Assert.Equal(new DateTime(2026, 11, 3, 18, 30, 0, DateTimeKind.Utc), utc);
        Assert.Equal(DateTimeKind.Utc, utc.Kind);
    }

    [Fact]
    public void Una_fecha_UTC_del_cliente_no_cambia()
    {
        var utc = new DateTime(2026, 11, 3, 18, 30, 0, DateTimeKind.Utc);

        Assert.Equal(utc, ZonaNegocio.DeLocalAUtc(utc));
    }

    [Fact]
    public void Una_fecha_Local_del_proceso_se_convierte_con_la_zona_del_proceso()
    {
        var local = new DateTime(2026, 11, 3, 12, 30, 0, DateTimeKind.Local);

        Assert.Equal(local.ToUniversalTime(), ZonaNegocio.DeLocalAUtc(local));
        Assert.Equal(local.ToUniversalTime(), ZonaNegocio.ComoUtc(local));
    }

    [Fact]
    public void Las_23_30_en_Mexico_ya_son_el_dia_siguiente_en_UTC()
    {
        var utc = ZonaNegocio.DeLocalAUtc(new DateTime(2026, 12, 31, 23, 30, 0));

        Assert.Equal(new DateTime(2027, 1, 1, 5, 30, 0, DateTimeKind.Utc), utc);
        Assert.Equal(new DateOnly(2026, 12, 31), ZonaNegocio.Hoy(utc));
        Assert.Equal(2026, ZonaNegocio.Hoy(utc).Year);
    }

    [Fact]
    public void Ida_y_vuelta_deja_la_misma_hora()
    {
        var local = new DateTime(2026, 5, 20, 7, 15, 42);

        Assert.Equal(local, ZonaNegocio.DeUtcALocal(ZonaNegocio.DeLocalAUtc(local)));
    }
}
