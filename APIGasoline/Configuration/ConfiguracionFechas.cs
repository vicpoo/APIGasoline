using System.Text.Json;
using APIGasoline.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace APIGasoline.Configuration;

/// <summary>
/// H-09 (corto plazo): contrato único de fechas de la API.
/// - Entrada: con offset, con "Z" o sin zona. Las que traen zona se convierten a la hora local del
///   servidor, vengan por JSON, formulario o query. Las que no traen zona se toman como hora local.
/// - Salida: siempre hora local SIN zona ("2026-11-03T12:30:00"). Única excepción: los campos cuyo
///   nombre termina en "Utc" (expiraEnUtc, refreshExpiraEnUtc), que van en UTC con "Z".
/// - El servidor debe correr en <see cref="ZonaHorariaApi.Id"/>: la BD guarda hora local sin zona.
/// Guardar en UTC es el cambio de fondo (H-09 a mediano plazo) y queda pendiente de decisión.
/// </summary>
public static class ConfiguracionFechas
{
    public static void ConfigurarMvc(MvcOptions opciones)
        => opciones.ModelBinderProviders.Insert(0, new FechaHoraLocalModelBinderProvider());

    public static void ConfigurarJson(JsonSerializerOptions opciones)
        => opciones.Converters.Add(new FechaHoraLocalJsonConverter());
}

/// <summary>Zona horaria en la que la API guarda y compara fechas (TZ del contenedor).</summary>
public static class ZonaHorariaApi
{
    public const string Id = "America/Mexico_City";

    /// <summary>
    /// true si <paramref name="zona"/> es la esperada. Compara reglas, no el nombre: en Windows la zona
    /// local se llama "Central Standard Time (Mexico)".
    /// </summary>
    public static bool EsLaEsperada(TimeZoneInfo zona)
        => zona.Id == Id || zona.HasSameRules(TimeZoneInfo.FindSystemTimeZoneById(Id));

    /// <summary>null si la zona sirve; si no, por qué.</summary>
    public static string? Problema(TimeZoneInfo zona)
        => EsLaEsperada(zona)
            ? null
            : $"El servidor corre en la zona \"{zona.Id}\" y la API guarda las fechas en hora local de {Id}. " +
              $"Configura TZ={Id} (H-09): con otra zona las ventanas de viajes, cargas y reportes se corren.";
}
