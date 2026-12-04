using APIGasoline.Domain.Entities;
using System.ComponentModel.DataAnnotations;

namespace APIGasoline.Contracts.Roles;

public class UpdateRolRequest
{
    [Required]
    [StringLength(Rol.NombreMaxLength)]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(Rol.DescripcionMaxLength)]
    public string? Descripcion { get; set; }

    public bool Activo { get; set; } = true;
}
