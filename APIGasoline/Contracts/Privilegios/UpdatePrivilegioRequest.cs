using APIGasoline.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Contracts.Privilegios;

/// <summary>La clave no se puede modificar, por eso no viene aquí.</summary>
public class UpdatePrivilegioRequest
{
    /// <summary>Opcional. Si no se manda, se toma el primer segmento de la clave.</summary>
    [StringLength(Privilegio.ModuloMaxLength)]
    public string? Modulo { get; set; }

    [Required]
    [StringLength(Privilegio.NombreMaxLength)]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(Privilegio.DescripcionMaxLength)]
    public string? Descripcion { get; set; }

    public AmbitoPrivilegio Ambito { get; set; } = AmbitoPrivilegio.Empresa;

    public bool Activo { get; set; } = true;
}
