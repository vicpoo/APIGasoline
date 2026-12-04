using System.Text.Json.Serialization;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Application.Features.Dispositivos.DTOs;

/// <summary>
/// Dispositivo registrado para push. H-23: el token FCM no sale en la respuesta ([JsonIgnore]): el
/// teléfono ya lo tiene y, filtrado, permitiría mandar notificaciones a ese dispositivo.
/// </summary>
public record DispositivoDto(
    Guid DispositivoEmpleadoId,
    Guid EmpresaId,
    Guid EmpleadoId,
    [property: JsonIgnore] string TokenFcm,
    PlataformaDispositivo Plataforma,
    bool Activo,
    DateTime FechaRegistro,
    DateTime? FechaUltimoUso);
