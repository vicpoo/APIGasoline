using System.Text.Json.Serialization;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Application.Features.Carros.DTOs;

/// <summary>
/// H-23: las llaves de los archivos en MinIO ([JsonIgnore]) solo sirven para firmar las URLs; al cliente
/// le llega únicamente la URL temporal (...Url). Exponer la llave revelaba la estructura del bucket.
/// </summary>
public record CarroDto(
    Guid CarroId,
    Guid EmpresaId,
    string Marca,
    string Modelo,
    int? Anio,
    string? Color,
    string Placas,
    /// <summary>Llave del archivo en el almacenamiento (lo que se guarda en BD).</summary>
    [property: JsonIgnore] string? FotoVehiculo,
    /// <summary>URL temporal para ver la foto (la llena el handler, no AutoMapper).</summary>
    string? FotoVehiculoUrl,
    decimal? CapacidadTanque,
    decimal KilometrajeActual,
    EstadoCarro Estado,
    /// <summary>"carro", "moto", "camioneta" o "camion".</summary>
    TipoVehiculo TipoVehiculo,
    /// <summary>Baja del carro (HU-AST-03).</summary>
    bool DadoDeBaja,
    DateTime? FechaBaja,
    string? MotivoBaja,
    DateTime? FechaAlta);
