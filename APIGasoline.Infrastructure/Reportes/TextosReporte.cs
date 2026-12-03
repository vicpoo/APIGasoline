using APIGasoline.Domain.Common;
using System.Globalization;
using APIGasoline.Application.Common.Fechas;
using APIGasoline.Application.Features.Reportes.DTOs;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Infrastructure.Reportes;

/// <summary>Textos y formatos que comparten el PDF y el Excel (mismo idioma y unidades que la app).</summary>
internal static class TextosReporte
{
    public static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-MX");

    public static string Titulo(ReporteFlotaDto r)
        => r.CarroId is not null && r.Carros.Count == 1
            ? $"Reporte del vehículo {r.Carros[0].Marca} {r.Carros[0].Modelo} ({r.Carros[0].Placas})"
            : "Reporte de la flota";

    /// <summary>"Del 01/10/2026 al 31/10/2026"; con el periodo por defecto lo dice (H-08).</summary>
    public static string Periodo(ReporteFlotaDto r)
        => $"Del {Fecha(r.Desde)} al {Fecha(r.Hasta)}" + (r.PeriodoPorDefecto ? " (último mes)" : "");

    /// <summary>H-09: la BD guarda UTC; los reportes se leen en la hora de México.</summary>
    public static DateTime Local(DateTime fechaUtc) => ZonaNegocio.DeUtcALocal(fechaUtc);

    public static string Fecha(DateTime fechaUtc) => Local(fechaUtc).ToString("dd/MM/yyyy", Cultura);

    public static string FechaHora(DateTime fechaUtc) => Local(fechaUtc).ToString("dd/MM/yyyy HH:mm", Cultura);

    public static string Numero(decimal valor) => valor.ToString("N2", Cultura);

    public static string Entero(int valor) => valor.ToString("N0", Cultura);

    public static string Dinero(decimal valor) => "$" + valor.ToString("N2", Cultura);

    public static string Opcional(decimal? valor, Func<decimal, string> formato) => valor is { } v ? formato(v) : "—";

    public static string Estado(CarroReporteDto carro) => carro.DadoDeBaja
        ? "Dado de baja"
        : carro.Estado switch
        {
            EstadoCarro.Disponible => "Disponible",
            EstadoCarro.Ocupado => "Ocupado",
            EstadoCarro.EnMantenimiento => "En mantenimiento",
            _ => carro.Estado.ToString(),
        };

    /// <summary>Texto de la columna "Centro de costos" cuando la carga (ni su viaje) tiene uno.</summary>
    public const string SinCentroCosto = "Sin centro de costos";

    public static string CentroCosto(CargaReporteDto carga) => carga.CentroCosto ?? SinCentroCosto;

    /// <summary>Precio por litro de una carga (— si no tiene monto).</summary>
    public static decimal? PrecioLitro(CargaReporteDto carga)
        => carga.Monto is { } monto && monto > 0 && carga.Litros > 0 ? Redondeo.DosDecimales(monto / carga.Litros) : null;

    /// <summary>Texto del enlace a Google Maps de una carga.</summary>
    public const string VerEnMapa = "Ver en mapa";

    /// <summary>Texto cuando la carga no tiene ubicación.</summary>
    public const string SinUbicacion = "Sin ubicación";

    /// <summary>
    /// Enlace que abre Google Maps con un pin en el punto de la carga (app o navegador).
    /// Coordenadas con punto decimal (cultura invariante) para que la URL sea válida.
    /// </summary>
    public static string? UrlMapa(CargaReporteDto carga)
        => carga is { Latitud: { } lat, Longitud: { } lng }
            ? $"https://www.google.com/maps/search/?api=1&query={lat.ToString(CultureInfo.InvariantCulture)},{lng.ToString(CultureInfo.InvariantCulture)}"
            : null;

    public static string Vehiculo(CarroReporteDto carro)
        => carro.Anio is { } anio ? $"{carro.Marca} {carro.Modelo} {anio}" : $"{carro.Marca} {carro.Modelo}";
}
