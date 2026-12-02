using System.Text.Json.Serialization;

namespace APIGasoline.Application.Features.Empleados.DTOs;

/// <summary>
/// H-23: las llaves de los archivos en MinIO ([JsonIgnore]) solo sirven para firmar las URLs; al cliente
/// le llega únicamente la URL temporal (...Url). Exponer la llave revelaba la estructura del bucket.
/// </summary>
public record EmpleadoDto(
    Guid EmpleadoId,
    Guid EmpresaId,
    Guid UsuarioId,
    string NombreCompleto,
    /// <summary>Llaves de los archivos en el almacenamiento (lo que se guarda en BD).</summary>
    [property: JsonIgnore] string? FotoPerfil,
    [property: JsonIgnore] string? FotoLicencia,
    /// <summary>URLs temporales para ver los archivos (las llena el handler, no AutoMapper).</summary>
    string? FotoPerfilUrl,
    string? FotoLicenciaUrl,
    bool TieneLicencia,
    /// <summary>Cuándo se subió la licencia (HU-LOG-01). null = pendiente.</summary>
    DateTime? FechaCargaLicencia,
    DateTime? FechaAlta);
