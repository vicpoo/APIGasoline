using APIGasoline.Domain.Entities;
using System.ComponentModel.DataAnnotations;

namespace APIGasoline.Contracts.Corporativos;

public class UpdateCorporativoRequest
{
    [Required]
    [StringLength(Corporativo.NombreMaxLength)]
    public string Nombre { get; set; } = string.Empty;

    public bool Activo { get; set; } = true;
}
