using APIGasoline.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Contracts.Notificaciones;

public class CreateNotificacionRequest
{
    [GuidNoVacio]
    public Guid EmpleadoDestinatarioId { get; set; }

    [Required]
    public TipoNotificacion? Tipo { get; set; }

    [GuidNoVacio]
    public Guid? ReferenciaId { get; set; }

    [StringLength(Notificacion.MensajeMaxLength)]
    public string? Mensaje { get; set; }
}
