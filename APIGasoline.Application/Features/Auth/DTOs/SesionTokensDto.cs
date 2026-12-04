using System.Text.Json.Serialization;
using APIGasoline.Application.Common.Fechas;

namespace APIGasoline.Application.Features.Auth.DTOs;

/// <summary>
/// Respuesta de POST /api/auth/refresh: JWT de acceso nuevo + refresh token nuevo (rotación).
/// El refresh token anterior deja de servir en cuanto se emite este.
/// VersionPrivilegios permite a la app saber si debe volver a descargar sus privilegios.
/// </summary>
public record SesionTokensDto(
    string Token,
    string TipoToken,
    [property: JsonConverter(typeof(FechaUtcJsonConverter))] DateTime ExpiraEnUtc,
    string RefreshToken,
    [property: JsonConverter(typeof(FechaUtcJsonConverter))] DateTime RefreshExpiraEnUtc,
    Guid SesionId,
    string VersionPrivilegios);
