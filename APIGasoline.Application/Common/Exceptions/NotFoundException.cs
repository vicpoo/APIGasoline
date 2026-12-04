namespace APIGasoline.Application.Common.Exceptions;

/// <summary>
/// El recurso no existe, o no es visible para la empresa del token (HTTP 404).
/// Sin <see cref="Codigo"/> responde con <see cref="CodigosError.NoEncontrado"/>.
/// </summary>
public class NotFoundException : Exception
{
    public NotFoundException(string message) : base(message)
    {
    }

    public NotFoundException(string message, string codigo) : base(message)
    {
        Codigo = codigo;
    }

    /// <summary>Código estable para la app; null usa el general.</summary>
    public string? Codigo { get; }
}
