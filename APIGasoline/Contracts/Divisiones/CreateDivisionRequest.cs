using APIGasoline.Domain.Entities;
using System.ComponentModel.DataAnnotations;

namespace APIGasoline.Contracts.Divisiones;

public class CreateDivisionRequest
{
    [GuidNoVacio]
    public Guid EmpresaId { get; set; }

    [Required]
    [StringLength(Division.NombreMaxLength)]
    public string Nombre { get; set; } = string.Empty;

    public bool Activo { get; set; } = true;
}
