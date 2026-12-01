namespace APIGasoline.Application.Common.Exceptions;

/// <summary>
/// Códigos estables que viajan en la extensión "codigo" de TODOS los errores de la API (ProblemDetails).
/// La app decide qué hacer con el código, nunca leyendo el texto del mensaje (que puede cambiar).
/// Los conflictos con significado propio (viaje en curso, cambio más reciente...) están en
/// <see cref="CodigosConflicto"/>; estos son los códigos generales de cada tipo de error.
/// </summary>
public static class CodigosError
{
    /// <summary>400: el cuerpo, la ruta o la consulta no pasan la validación automática (JSON inválido, campo obligatorio...).</summary>
    public const string Validacion = "VALIDACION";

    /// <summary>400: datos que dependen de otras entidades no son válidos (<see cref="BadRequestException"/>), o el cuerpo está mal formado.</summary>
    public const string SolicitudNoValida = "SOLICITUD_NO_VALIDA";

    /// <summary>400: una regla del dominio rechazó la operación.</summary>
    public const string ReglaNegocio = "REGLA_NEGOCIO";

    /// <summary>401: falta la sesión, el token no es válido o las credenciales son incorrectas.</summary>
    public const string NoAutenticado = "NO_AUTENTICADO";

    /// <summary>403: hay sesión, pero sin permiso para la operación.</summary>
    public const string AccesoDenegado = "ACCESO_DENEGADO";

    /// <summary>404: el recurso no existe (o no es de la empresa del token).</summary>
    public const string NoEncontrado = "NO_ENCONTRADO";

    /// <summary>409: conflicto sin un código más específico.</summary>
    public const string Conflicto = "CONFLICTO";

    /// <summary>409: otro usuario modificó el mismo registro al mismo tiempo.</summary>
    public const string ModificadoPorOtro = "MODIFICADO_POR_OTRO";

    /// <summary>409: un índice único rechazó el dato (ya existe uno igual).</summary>
    public const string Duplicado = "DUPLICADO";

    /// <summary>413: el cuerpo o el archivo excede el tamaño permitido.</summary>
    public const string ArchivoDemasiadoGrande = "ARCHIVO_DEMASIADO_GRANDE";

    /// <summary>429: demasiados intentos; esperar lo que indica Retry-After.</summary>
    public const string DemasiadasSolicitudes = "DEMASIADAS_SOLICITUDES";

    /// <summary>503 con Retry-After: chocó con otra operación simultánea; repetir la misma petición.</summary>
    public const string ReintentarMasTarde = "REINTENTAR";

    /// <summary>503: el almacenamiento de archivos no responde.</summary>
    public const string AlmacenamientoNoDisponible = "ALMACENAMIENTO_NO_DISPONIBLE";

    /// <summary>500: error no controlado.</summary>
    public const string ErrorInterno = "ERROR_INTERNO";
}
