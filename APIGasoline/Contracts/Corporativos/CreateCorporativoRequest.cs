using APIGasoline.Domain.Entities;
using System.ComponentModel.DataAnnotations;

namespace APIGasoline.Contracts.Corporativos;

public class CreateCorporativoRequest
{
    [GuidNoVacio]
    public Guid EmpresaId { get; set; }

    [Required]
    [StringLength(Corporativo.NombreMaxLength)]
    public string Nombre { get; set; } = string.Empty;

    public bool Activo { get; set; } = true;
}
