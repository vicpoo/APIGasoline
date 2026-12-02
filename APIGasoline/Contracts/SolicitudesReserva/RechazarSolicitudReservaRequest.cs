using APIGasoline.Domain.Entities;
using System.ComponentModel.DataAnnotations;

namespace APIGasoline.Contracts.SolicitudesReserva;

public class RechazarSolicitudReservaRequest
{
    /// <summary>
    /// OBSOLETO (F008): se ignora. El confirmador es siempre el empleado del token.
    /// Se acepta para no romper las apps que todavía lo mandan.
    /// </summary>
    [Obsolete("Se ignora: el confirmador es el empleado del token. Se retira en la versión 3.0.0, no antes del 2027-03-01 (H-21).")]
    public Guid? EmpleadoConfirmadorId { get; set; }

    [Required]
    [StringLength(SolicitudReserva.MotivoMaxLength)]
    public string Motivo { get; set; } = string.Empty;
}
