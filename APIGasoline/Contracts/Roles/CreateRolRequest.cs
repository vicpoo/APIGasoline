using APIGasoline.Domain.Entities;
using System.ComponentModel.DataAnnotations;

namespace APIGasoline.Contracts.Roles;

public class CreateRolRequest
{
    /// <summary>null = rol global; con valor = rol exclusivo de esa empresa.</summary>
    [GuidNoVacio]
    public Guid? EmpresaId { get; set; }

    [Required]
    [StringLength(Rol.NombreMaxLength)]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(Rol.DescripcionMaxLength)]
    public string? Descripcion { get; set; }

    public bool Activo { get; set; } = true;
}
