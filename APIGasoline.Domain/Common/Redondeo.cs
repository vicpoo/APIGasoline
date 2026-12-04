namespace APIGasoline.Domain.Common;

/// <summary>
/// H-27: un solo criterio de redondeo para cantidades que ve el usuario (km/L, precio por litro, totales
/// de reportes). Antes unas usaban el redondeo bancario de Math.Round y otras AwayFromZero, y el mismo
/// dato podía salir distinto en la app y en el reporte.
/// </summary>
public static class Redondeo
{
    /// <summary>2 decimales; los medios se redondean hacia arriba (2.345 → 2.35), como en una calculadora.</summary>
    public static decimal DosDecimales(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);
}
