using APIGasoline.Domain.Entities;
using APIGasoline.Application.Common.Security;
using System.ComponentModel.DataAnnotations;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Contracts.Usuarios;

public class CreateUsuarioRequest
{
    [Required]
    [EmailAddress]
    [StringLength(Usuario.EmailMaxLength)]
    public string Email { get; set; } = string.Empty;

    /// <summary>Contraseña en texto plano; la API solo guarda su hash.</summary>
    [Required]
    [StringLength(PasswordPolicy.MaxLength, MinimumLength = PasswordPolicy.MinLength)]
    public string Password { get; set; } = string.Empty;

    public EstadoUsuario Estado { get; set; } = EstadoUsuario.Activo;

    /// <summary>
    /// Empresa de la cuenta. Un administrador de empresa puede omitirla (se usa la suya) y no puede
    /// poner otra. La plataforma puede omitirla para crear una cuenta sin empresa (se le asigna al
    /// crearle su empleado).
    /// </summary>
    public Guid? EmpresaId { get; set; }
}
