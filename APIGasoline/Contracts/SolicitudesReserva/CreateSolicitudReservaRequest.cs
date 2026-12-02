using APIGasoline.Domain.Entities;
using System.ComponentModel.DataAnnotations;

namespace APIGasoline.Contracts.SolicitudesReserva;

public class CreateSolicitudReservaRequest
{
    /// <summary>
    /// UUID de la solicitud generado en el teléfono (offline-first, opcional, H-06). Si se manda, reintentar
    /// con el mismo id regresa la solicitud ya creada en lugar de un 409.
    /// </summary>
    [GuidNoVacio]
    public Guid? SolicitudReservaId { get; set; }

    [GuidNoVacio]
    public Guid EmpresaId { get; set; }

    [GuidNoVacio]
    public Guid CarroId { get; set; }

    [GuidNoVacio]
    public Guid EmpleadoSolicitanteId { get; set; }

    /// <summary>v8. Para qué necesita el carro (se ve en el detalle de la solicitud).</summary>
    [Required(AllowEmptyStrings = false)]
    [StringLength(SolicitudReserva.MotivoMaxLength)]
    public string Motivo { get; set; } = string.Empty;
}
