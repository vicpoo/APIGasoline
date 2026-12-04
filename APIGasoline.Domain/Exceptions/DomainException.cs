namespace APIGasoline.Domain.Exceptions;

/// <summary>
/// Se lanza cuando se viola una regla de negocio del dominio (HTTP 400).
/// <see cref="Codigo"/> es opcional: sin él la API responde con el código general de regla de negocio.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message)
    {
    }

    public DomainException(string message, string codigo) : base(message)
    {
        Codigo = codigo;
    }

    /// <summary>Código estable para la app; null usa el general.</summary>
    public string? Codigo { get; }
}
