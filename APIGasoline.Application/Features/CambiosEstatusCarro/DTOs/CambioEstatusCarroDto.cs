using System.Text.Json.Serialization;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Application.Features.CambiosEstatusCarro.DTOs;

/// <summary>
/// H-23: las llaves de los archivos en MinIO ([JsonIgnore]) solo sirven para firmar las URLs; al cliente
/// le llega únicamente la URL temporal (...Url). Exponer la llave revelaba la estructura del bucket.
/// </summary>
public record CambioEstatusCarroDto(
    Guid CambioEstatusCarroId,
    Guid EmpresaId,
    Guid CarroId,
    Guid EmpleadoId,
    Guid? ViajeAfectadoId,
    EstadoCarro EstatusAnterior,
    EstadoCarro EstatusNuevo,
    /// <summary>Clasificación del cambio (falla_mecanica y choque_o_golpe = percances).</summary>
    TipoMotivoCambio? TipoMotivo,
    string? Motivo,
    /// <summary>Llave de la foto de evidencia (lo que se guarda en BD).</summary>
    [property: JsonIgnore] string? FotoEvidencia,
    /// <summary>URL temporal de la foto (la llena el handler, no AutoMapper).</summary>
    string? FotoEvidenciaUrl,
    DateTime? FechaCambio,
    DateTime? FechaRecepcion);
