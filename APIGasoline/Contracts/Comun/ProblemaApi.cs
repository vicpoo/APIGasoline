namespace APIGasoline.Contracts.Comun;

/// <summary>
/// Forma de TODOS los errores de la API (application/problem+json). Solo documenta el contrato en
/// OpenAPI (H-22): la respuesta real la arma RespuestaProblema / ValidacionModelo.
/// </summary>
public sealed class ProblemaApi
{
    /// <summary>Código HTTP (400, 401, 403, 404, 409, 429, 500, 503).</summary>
    public int Status { get; init; }

    /// <summary>Resumen corto del error.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Explicación en español para mostrar al usuario.</summary>
    public string Detail { get; init; } = string.Empty;

    /// <summary>
    /// Código estable para que el cliente decida qué hacer sin leer el texto (VALIDACION, NO_ENCONTRADO,
    /// VIAJE_EN_CURSO, PLACAS_DUPLICADAS...). Siempre viene. Ver docs/FuncionamientoAPI.md.
    /// </summary>
    public string Codigo { get; init; } = string.Empty;

    /// <summary>Solo con codigo = VALIDACION: los mensajes por campo (nombre del campo en camelCase).</summary>
    public IDictionary<string, string[]>? Errors { get; init; }
}
