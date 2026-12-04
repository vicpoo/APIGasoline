namespace APIGasoline.Architecture.Tests;

/// <summary>
/// H-26: Application solo expone lo que usan la API, Infrastructure o las firmas públicas: Commands,
/// Queries, DTOs, interfaces, excepciones y settings. Handlers, perfiles de AutoMapper, validadores y
/// helpers son internal (MediatR y AutoMapper los registran igual: recorren todos los tipos del
/// ensamblado). Las pruebas los ven con InternalsVisibleTo. Un tipo público nuevo que no siga las reglas
/// debe agregarse a <see cref="PublicosPermitidos"/> a propósito.
/// </summary>
public sealed class SuperficieApplicationTests
{
    /// <summary>Públicos por necesidad, fuera de las reglas generales (los usa la API o Infrastructure).</summary>
    private static readonly HashSet<string> PublicosPermitidos =
    [
        "DependencyInjection",        // AddApplication() en Program
        "ReglasCorreccion",           // correcciones auditadas (Infrastructure)
        "ZonaNegocio",                // fechas en los bordes (API e Infrastructure, H-09)
        "MensajePush",                // contrato de IPushNotificationService
        "ResultadoPush",
        "TokenGenerado",              // contrato de IJwtTokenGenerator
        "TokenUsuario",
        "ArchivoEntrada",             // archivos que la API pasa a los Commands
        "ProcesadorOutbox",           // lo corre el OutboxWorker (Infrastructure)
        "DefinicionPrivilegio",       // firma pública de Permisos.Catalogo
        "PasswordPolicy",
        "Permisos",                   // [RequierePrivilegio] en los controladores
        "DatosClienteSesion",
        "ValidadorCredenciales",
        "TipoFotoEmpleado",           // parámetros de Commands y rutas
        "ExportadorGpx",              // GET .../puntos-ruta/gpx
        "MomentoTablero",
    ];

    [Fact]
    public void Application_solo_expone_contratos()
    {
        var publicos = Ensamblados.Application.GetExportedTypes()
            .Where(t => !t.IsNested && !EsContrato(t) && !PublicosPermitidos.Contains(NombreSinGenericos(t)))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(publicos.Count == 0,
            $"Tipos públicos nuevos en Application (hazlos internal sealed o agrégalos a la lista): {string.Join(", ", publicos)}");
    }

    [Fact]
    public void Ningun_handler_es_publico()
    {
        var handlers = Ensamblados.Application.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && ImplementaHandler(t))
            .ToList();

        Assert.NotEmpty(handlers);
        var publicos = handlers.Where(t => t.IsPublic).Select(t => t.Name).ToList();
        Assert.True(publicos.Count == 0, $"Handlers públicos (deben ser internal sealed): {string.Join(", ", publicos)}");
    }

    private static bool EsContrato(Type t)
    {
        var ns = t.Namespace ?? string.Empty;
        return t.IsInterface
            || ns.EndsWith(".DTOs", StringComparison.Ordinal)
            || ns.EndsWith(".Common.Exceptions", StringComparison.Ordinal)
            || (ns.EndsWith(".Commands", StringComparison.Ordinal) && t.Name.EndsWith("Command", StringComparison.Ordinal))
            || (ns.EndsWith(".Queries", StringComparison.Ordinal) && t.Name.EndsWith("Query", StringComparison.Ordinal))
            || t.Name.EndsWith("Settings", StringComparison.Ordinal);
    }

    private static bool ImplementaHandler(Type t)
        => t.GetInterfaces().Any(i => i.IsGenericType && (
            i.GetGenericTypeDefinition() == typeof(MediatR.IRequestHandler<,>) ||
            i.GetGenericTypeDefinition() == typeof(MediatR.IRequestHandler<>) ||
            i.GetGenericTypeDefinition() == typeof(MediatR.INotificationHandler<>)));

    private static string NombreSinGenericos(Type t)
    {
        var indice = t.Name.IndexOf('`');
        return indice < 0 ? t.Name : t.Name[..indice];
    }
}
