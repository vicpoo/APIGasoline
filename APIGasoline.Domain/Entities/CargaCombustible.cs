using APIGasoline.Domain.Common;
using APIGasoline.Domain.Exceptions;

namespace APIGasoline.Domain.Entities;

public class CargaCombustible
{
    public const decimal LitrosMaximo = 999999.99m;     // decimal(8,2)
    public const decimal MontoMaximo = 99999999.99m;    // decimal(10,2)
    public const int FotoMaxLength = 255;

    public Guid CargaCombustibleId { get; private set; } = Guid.CreateVersion7();
    public Guid EmpresaId { get; private set; }
    public Guid ViajeId { get; private set; }

    /// <summary>Centro de costos al que se carga el gasto (opcional). Debe ser de la misma empresa.</summary>
    public Guid? CentroCostoId { get; private set; }
    public decimal Litros { get; private set; }
    public decimal? Monto { get; private set; }

    public string FotoComprobante { get; private set; } = string.Empty;

    public DateTime FechaCarga { get; private set; }

    public decimal? UbicacionLat { get; private set; }
    public decimal? UbicacionLng { get; private set; }

    /// <summary>
    /// Cuándo llegó la foto del comprobante a MinIO. null = el registro ya está en el servidor
    /// pero la foto todavía no (comprobante pendiente; genera alerta en la revisión de combustible).
    /// </summary>
    public DateTime? FechaSubidaComprobante { get; private set; }

    /// <summary>true si litros o monto se corrigieron después de capturarse. El detalle está en auditoria_evento.</summary>
    public bool Corregido { get; private set; }

    /// <summary>Hora del servidor en que llegó la carga (la pone la BD). Reemplaza al antiguo campo "sincronizado".</summary>
    public DateTime? FechaRecepcion { get; private set; }

    // Requerido por Entity Framework
    private CargaCombustible()
    {
    }

    public static CargaCombustible Crear(
        Guid empresaId,
        Guid viajeId,
        decimal litros,
        decimal? monto,
        string fotoComprobante,
        DateTime fechaCarga,
        decimal? lat,
        decimal? lng,
        Guid? cargaCombustibleId = null,
        Guid? centroCostoId = null)
    {
        if (empresaId == Guid.Empty)
            throw new DomainException("El id de la empresa es obligatorio.");

        if (viajeId == Guid.Empty)
            throw new DomainException("El id del viaje es obligatorio.");

        if (cargaCombustibleId == Guid.Empty)
            throw new DomainException("El id de la carga de combustible no es válido.");

        var carga = new CargaCombustible
        {
            EmpresaId = empresaId,
            ViajeId = viajeId
        };

        // El id se puede generar antes para armar la llave del comprobante en MinIO
        if (cargaCombustibleId is { } id)
            carga.CargaCombustibleId = id;

        carga.CambiarCentroCosto(centroCostoId);
        carga.CambiarDatos(litros, monto, fotoComprobante, fechaCarga, lat, lng);

        return carga;
    }

    public void CambiarDatos(decimal litros, decimal? monto, string fotoComprobante, DateTime fechaCarga, decimal? lat, decimal? lng)
    {
        if (litros <= 0 || litros > LitrosMaximo)
            throw new DomainException($"Los litros deben ser mayores a 0 y menores o iguales a {LitrosMaximo}.");

        if (monto is not null && (monto < 0 || monto > MontoMaximo))
            throw new DomainException($"El monto debe estar entre 0 y {MontoMaximo}.");

        var foto = fotoComprobante?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(foto))
            throw new DomainException("La foto del comprobante es obligatoria.");

        if (foto.Length > FotoMaxLength)
            throw new DomainException($"La ruta del comprobante no puede exceder {FotoMaxLength} caracteres.");

        if (fechaCarga == default)
            throw new DomainException("La fecha de carga es obligatoria.");

        if ((lat is null) != (lng is null))
            throw new DomainException("La ubicación debe incluir latitud y longitud juntas.");

        if (lat is < -90m or > 90m)
            throw new DomainException("La latitud debe estar entre -90 y 90.");

        if (lng is < -180m or > 180m)
            throw new DomainException("La longitud debe estar entre -180 y 180.");

        Litros = litros;
        Monto = monto;
        FotoComprobante = foto;
        // La columna timestamp guarda segundos; se trunca para comparar igual que en la BD
        FechaCarga = new DateTime(fechaCarga.Ticks - (fechaCarga.Ticks % TimeSpan.TicksPerSecond), fechaCarga.Kind);
        UbicacionLat = lat;
        UbicacionLng = lng;
    }

    /// <summary>
    /// Completa la ubicación de una carga que llegó SIN ella (estimada con la ruta GPS del viaje).
    /// Si la carga ya tiene ubicación no la cambia: la que mandó el teléfono es más exacta.
    /// </summary>
    /// <returns>true si se asignó la ubicación.</returns>
    public bool CompletarUbicacion(decimal lat, decimal lng)
    {
        if (UbicacionLat is not null || UbicacionLng is not null)
            return false;

        if (lat is < -90m or > 90m)
            throw new DomainException("La latitud debe estar entre -90 y 90.");

        if (lng is < -180m or > 180m)
            throw new DomainException("La longitud debe estar entre -180 y 180.");

        UbicacionLat = lat;
        UbicacionLng = lng;
        return true;
    }

    /// <summary>Asigna o quita (null) el centro de costos de la carga.</summary>
    public void CambiarCentroCosto(Guid? centroCostoId)
    {
        if (centroCostoId == Guid.Empty)
            throw new DomainException("El id del centro de costo no es válido.");

        CentroCostoId = centroCostoId;
    }

    /// <summary>Registra que la foto del comprobante ya está en el almacenamiento.</summary>
    public void MarcarComprobanteSubido(DateTime fecha)
    {
        if (fecha == default)
            throw new DomainException("La fecha de subida del comprobante es obligatoria.");

        FechaSubidaComprobante = fecha;
    }

    /// <summary>
    /// Marca la carga como corregida después de capturarse (litros, monto, fecha o comprobante).
    /// </summary>
    public void MarcarCorregida() => Corregido = true;

    public decimal? PrecioPorLitro => Monto is null ? null : Redondeo.DosDecimales(Monto.Value / Litros);
}
