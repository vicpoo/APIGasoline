using APIGasoline.Domain.Enums;

namespace APIGasoline.Domain.ReadModels;

/// <summary>Fila del listado de usuarios: lo que se muestra, sin el hash de la contraseña (H-24).</summary>
public sealed record UsuarioListado(Guid UsuarioId, string Email, EstadoUsuario Estado, DateTime? FechaRegistro, Guid? EmpresaId);
