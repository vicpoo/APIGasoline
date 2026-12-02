using APIGasoline.Domain.Entities;
using System.ComponentModel.DataAnnotations;

namespace APIGasoline.Contracts.Empresas;

public class UpdateEmpresaRequest
{
    [Required]
    [StringLength(Empresa.NombreMaxLength)]
    public string Nombre { get; set; } = string.Empty;

    /// <summary>HU-ADM-01: empresa activa o inactiva. Si no viene, no cambia.</summary>
    public bool? Activo { get; set; }
}
