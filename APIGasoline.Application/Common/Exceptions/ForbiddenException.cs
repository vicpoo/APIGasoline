namespace APIGasoline.Application.Common.Exceptions;

/// <summary>
/// Autenticado, pero sin permiso para continuar (HTTP 403). Ej. usuario inactivo.
/// Sin <see cref="Codigo"/> responde con <see cref="CodigosError.AccesoDenegado"/>.
/// </summary>
public class ForbiddenException : Exception
{
    public ForbiddenException(string message) : base(message)
    {
    }

    public ForbiddenException(string message, string codigo) : base(message)
    {
        Codigo = codigo;
    }

    /// <summary>Código estable para la app; null usa el general.</summary>
    public string? Codigo { get; }
}
