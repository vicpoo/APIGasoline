using APIGasoline.Domain.Exceptions;

namespace APIGasoline.Domain.Common;

/// <summary>
/// H-27: regla única del kilometraje (odómetro) para carros y viajes. Antes cada entidad tenía su propia
/// copia del máximo y del mensaje.
/// </summary>
public static class Kilometraje
{
    /// <summary>Límite de la columna decimal(10,2).</summary>
    public const decimal Maximo = 99999999.99m;

    /// <param name="cual">Texto para el mensaje ("inicial", "final"…); null si no hace falta.</param>
    public static void Validar(decimal kilometraje, string? cual = null)
    {
        if (kilometraje < 0 || kilometraje > Maximo)
        {
            var nombre = cual is null ? "El kilometraje" : $"El kilometraje {cual}";
            throw new DomainException($"{nombre} debe estar entre 0 y {Maximo}.");
        }
    }
}
