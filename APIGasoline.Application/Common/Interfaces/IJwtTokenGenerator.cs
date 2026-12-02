namespace APIGasoline.Application.Common.Interfaces;

/// <summary>
/// Datos que viajan como claims dentro del token.
/// SesionId = sesión (refresh token) que emitió este JWT; va en el claim "sid".
/// Origen (H-16) = de dónde se inició la sesión (plataforma del login); va en el claim "origen" y es lo
/// que la auditoría registra como origen. null si el login no dijo la plataforma.
/// </summary>
public record TokenUsuario(
    Guid UsuarioId,
    string Email,
    Guid? EmpleadoId,
    Guid? EmpresaId,
    IReadOnlyList<string> Roles,
    Guid? SesionId = null,
    APIGasoline.Domain.Enums.OrigenAuditoria? Origen = null);

public record TokenGenerado(string Token, DateTime ExpiraEnUtc);

/// <summary>
/// Genera el JWT de acceso. La implementación vive en Infrastructure.
/// </summary>
public interface IJwtTokenGenerator
{
    TokenGenerado Generar(TokenUsuario usuario);
}
