using APIGasoline.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Contracts.CambiosEstatusCarro;

public class CambiarEstatusCarroRequest
{
    [GuidNoVacio]
    public Guid CarroId { get; set; }

    /// <summary>
    /// OBSOLETO (F008): se ignora. Quien hace el cambio es siempre el empleado del token.
    /// Se acepta para no romper las apps que todavía lo mandan.
    /// </summary>
    [Obsolete("Se ignora: quien hace el cambio es el empleado del token. Se retira en la versión 3.0.0, no antes del 2027-03-01 (H-21).")]
    public Guid? EmpleadoId { get; set; }

    [Required]
    public EstadoCarro? EstatusNuevo { get; set; }

    /// <summary>Obligatorio para mandar a mantenimiento.</summary>
    [StringLength(CambioEstatusCarro.MotivoMaxLength)]
    public string? Motivo { get; set; }

    /// <summary>Si viene y el viaje está en curso, se interrumpe.</summary>
    [GuidNoVacio]
    public Guid? ViajeAfectadoId { get; set; }

    /// <summary>Solo para registros offline; si no viene, se usa la hora del servidor.</summary>
    public DateTime? FechaCambio { get; set; }

    /// <summary>
    /// Clasificación del cambio: liberacion, fallaMecanica, choqueOGolpe, servicio, emergencia u otro.
    /// fallaMecanica y choqueOGolpe forman el registro de percances.
    /// </summary>
    public TipoMotivoCambio? TipoMotivo { get; set; }
}
