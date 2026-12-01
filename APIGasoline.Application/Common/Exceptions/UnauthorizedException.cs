namespace APIGasoline.Application.Common.Exceptions;

/// <summary>
/// Credenciales inválidas (HTTP 401).
/// Sin <see cref="Codigo"/> responde con <see cref="CodigosError.NoAutenticado"/>.
/// </summary>
public class UnauthorizedException : Exception
{
    public UnauthorizedException(string message) : base(message)
    {
    }

    public UnauthorizedException(string message, string codigo) : base(message)
    {
        Codigo = codigo;
    }

    /// <summary>Código estable para la app (por ejemplo, por qué se rechazó el refresh); null usa el general.</summary>
    public string? Codigo { get; }
}
