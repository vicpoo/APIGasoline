using APIGasoline.Domain.Entities;
using System.ComponentModel.DataAnnotations;

namespace APIGasoline.Contracts.Empresas;

public class CreateEmpresaRequest
{
    [Required]
    [StringLength(Empresa.NombreMaxLength)]
    public string Nombre { get; set; } = string.Empty;
}
