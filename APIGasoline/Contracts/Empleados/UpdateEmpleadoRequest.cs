using APIGasoline.Domain.Entities;
using System.ComponentModel.DataAnnotations;

namespace APIGasoline.Contracts.Empleados;

public class UpdateEmpleadoRequest
{
    [GuidNoVacio]
    public Guid EmpresaId { get; set; }

    [GuidNoVacio]
    public Guid UsuarioId { get; set; }

    [Required]
    [StringLength(Empleado.NombreCompletoMaxLength)]
    public string NombreCompleto { get; set; } = string.Empty;
}
