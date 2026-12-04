namespace APIGasoline.Application.Common.Exceptions;

/// <summary>
/// Datos de entrada inválidos que dependen de otras entidades
/// (por ejemplo: la división no pertenece al corporativo indicado).
/// Sin <see cref="Codigo"/> responde con <see cref="CodigosError.SolicitudNoValida"/>.
/// </summary>
public class BadRequestException : Exception
{
    public BadRequestException(string message) : base(message)
    {
    }

    public BadRequestException(string message, string codigo) : base(message)
    {
        Codigo = codigo;
    }

    /// <summary>Código estable para la app; null usa el general.</summary>
    public string? Codigo { get; }
}
