namespace APIGasoline.Application.Common.Interfaces;

/// <summary>
/// H-30: qué llaves de archivos siguen en uso en la BD (fotos de carros, empleados, viajes, cargas y
/// cambios de estatus). La implementación vive en Infrastructure y lee todas las empresas.
/// </summary>
public interface IReferenciasArchivo
{
    Task<bool> EstaReferenciadaAsync(string llave, CancellationToken cancellationToken = default);

    /// <summary>Todas las llaves en uso (para la conciliación contra el bucket).</summary>
    Task<IReadOnlySet<string>> GetLlavesEnUsoAsync(CancellationToken cancellationToken = default);
}
