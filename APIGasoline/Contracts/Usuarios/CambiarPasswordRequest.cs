using APIGasoline.Application.Common.Security;
using System.ComponentModel.DataAnnotations;

namespace APIGasoline.Contracts.Usuarios;

public class CambiarPasswordRequest
{
    [Required]
    public string PasswordActual { get; set; } = string.Empty;

    [Required]
    [StringLength(PasswordPolicy.MaxLength, MinimumLength = PasswordPolicy.MinLength)]
    public string PasswordNueva { get; set; } = string.Empty;
}
