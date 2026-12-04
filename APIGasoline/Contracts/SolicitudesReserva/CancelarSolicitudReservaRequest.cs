using APIGasoline.Domain.Entities;
using System.ComponentModel.DataAnnotations;

namespace APIGasoline.Contracts.SolicitudesReserva;

public class CancelarSolicitudReservaRequest
{
    [StringLength(SolicitudReserva.MotivoMaxLength)]
    public string? Motivo { get; set; }
}
