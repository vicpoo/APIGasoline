using APIGasoline.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Contracts.Carros;

public class CreateCarroRequest
{
    /// <summary>
    /// UUID del carro generado en el teléfono (offline-first, opcional, H-06). Si se manda, reintentar con el
    /// mismo id regresa el carro ya creado en lugar de un 409 por las placas.
    /// </summary>
    [GuidNoVacio]
    public Guid? CarroId { get; set; }

    [GuidNoVacio]
    public Guid EmpresaId { get; set; }

    [Required]
    [StringLength(Carro.MarcaMaxLength)]
    public string Marca { get; set; } = string.Empty;

    [Required]
    [StringLength(Carro.ModeloMaxLength)]
    public string Modelo { get; set; } = string.Empty;

    public int? Anio { get; set; }

    [StringLength(Carro.ColorMaxLength)]
    public string? Color { get; set; }

    [Required]
    [StringLength(Carro.PlacasMaxLength)]
    public string Placas { get; set; } = string.Empty;

    public decimal? CapacidadTanque { get; set; }

    /// <summary>H-21: obligatorio. Antes era decimal y, si el cliente lo omitía, llegaba 0 y pasaba la validación.</summary>
    [Required]
    public decimal? KilometrajeActual { get; set; }

    public EstadoCarro Estado { get; set; } = EstadoCarro.Disponible;

    /// <summary>"carro", "moto", "camioneta" o "camion". Si no se manda, es "carro".</summary>
    public TipoVehiculo TipoVehiculo { get; set; } = TipoVehiculo.Carro;

    /// <summary>
    /// Cuándo se hizo el cambio en el celular (hora con zona, ej. "2026-11-23T10:00:00-06:00"). Opcional.
    /// Si otro celular ya guardó un cambio más reciente del carro, este no se aplica (409 CAMBIO_MAS_RECIENTE).
    /// Sin ella se usa la hora del servidor.
    /// </summary>
    public DateTime? FechaEdicion { get; set; }
}
