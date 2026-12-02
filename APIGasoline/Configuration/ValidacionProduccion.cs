using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Security;
using APIGasoline.Infrastructure.Storage;

namespace APIGasoline.Configuration;

/// <summary>
/// H-11: en producción la API no arranca con valores de ejemplo ni con opciones abiertas. Revisa todo junto
/// y lista todos los problemas de una vez (para no corregirlos de uno en uno).
/// Se aplica en cualquier ambiente que no sea Development ni Pruebas.
/// </summary>
public static class ValidacionProduccion
{
    /// <summary>Ambientes donde se permiten valores de ejemplo (llave de desarrollo, "auto", "*").</summary>
    public static bool Aplica(IHostEnvironment ambiente)
        => !ambiente.IsDevelopment() && !ambiente.IsEnvironment("Pruebas");

    /// <summary>Palabras de los valores de ejemplo (.env.production.example, README): una llave real no las tiene.</summary>
    private static readonly string[] PalabrasDeEjemplo =
        ["cambia", "change", "ejemplo", "example", "placeholder", "secreto", "secret", "password", "contrasena", "llave", "xxxx"];

    /// <summary>Bits por carácter mínimos para la llave JWT. Una generada con "openssl rand -base64 48" anda por 5.5.</summary>
    public const double EntropiaMinimaJwt = 3.5;

    public const int CaracteresDistintosMinimosJwt = 16;

    public static void Exigir(IConfiguration configuracion, IHostEnvironment ambiente, MinioSettings minio, string? jwtKey)
    {
        if (!Aplica(ambiente))
            return;

        var errores = Errores(configuracion, minio, jwtKey);

        if (errores.Count > 0)
        {
            throw new InvalidOperationException(
                $"La configuración de {ambiente.EnvironmentName} no es segura:{Environment.NewLine}- " +
                string.Join($"{Environment.NewLine}- ", errores));
        }
    }

    /// <summary>Los problemas de configuración para producción (vacío = todo bien). Pura, para probarla.</summary>
    public static IReadOnlyList<string> Errores(IConfiguration configuracion, MinioSettings minio, string? jwtKey, TimeZoneInfo? zonaLocal = null)
    {
        var errores = new List<string>();

        if (ZonaHorariaApi.Problema(zonaLocal ?? TimeZoneInfo.Local) is { } zona)
            errores.Add(zona);

        if (ProblemaJwt(jwtKey) is { } jwt)
            errores.Add(jwt);

        if (minio.PublicEndpointEsAuto || string.IsNullOrWhiteSpace(minio.PublicEndpoint))
        {
            errores.Add("Minio:PublicEndpoint (MINIO_PUBLIC_ENDPOINT) debe ser la IP pública o el dominio fijo del servidor, " +
                        "no \"auto\" ni vacío: con \"auto\" el host lo decide el cliente (A003).");
        }

        var hosts = configuracion["AllowedHosts"];
        if (string.IsNullOrWhiteSpace(hosts) || hosts.Split(';', StringSplitOptions.TrimEntries).Contains("*"))
            errores.Add("AllowedHosts (ALLOWED_HOSTS) debe listar los hosts de la API (ej. \"3.140.10.20;localhost\"), no \"*\".");

        var adminPassword = configuracion["Seguridad:AdminPassword"];
        if (!string.IsNullOrWhiteSpace(adminPassword) && ProblemaPasswordAdmin(adminPassword) is { } admin)
            errores.Add(admin);

        return errores;
    }

    /// <summary>null si la llave sirve para producción; si no, por qué.</summary>
    public static string? ProblemaJwt(string? llave)
    {
        if (string.IsNullOrWhiteSpace(llave) || llave.Length < 32)
            return "Jwt:Key (JWT_KEY) debe tener al menos 32 caracteres.";

        if (ContieneEjemplo(llave))
            return "Jwt:Key (JWT_KEY) es la llave de ejemplo. Genera una con: openssl rand -base64 48";

        if (llave.Distinct().Count() < CaracteresDistintosMinimosJwt || Entropia(llave) < EntropiaMinimaJwt)
            return "Jwt:Key (JWT_KEY) es demasiado predecible. Genera una con: openssl rand -base64 48";

        return null;
    }

    /// <summary>La contraseña del administrador inicial cumple la misma política que la de los demás usuarios.</summary>
    public static string? ProblemaPasswordAdmin(string password)
    {
        if (ContieneEjemplo(password))
            return "Seguridad:AdminPassword (ADMIN_PASSWORD) es la contraseña de ejemplo: cámbiala.";

        try
        {
            PasswordPolicy.Validar(password);
            return null;
        }
        catch (BadRequestException ex)
        {
            return $"Seguridad:AdminPassword (ADMIN_PASSWORD): {ex.Message}";
        }
    }

    private static bool ContieneEjemplo(string valor)
        => PalabrasDeEjemplo.Any(palabra => valor.Contains(palabra, StringComparison.OrdinalIgnoreCase));

    /// <summary>Entropía de Shannon en bits por carácter.</summary>
    private static double Entropia(string valor)
        => valor
            .GroupBy(c => c)
            .Select(g => (double)g.Count() / valor.Length)
            .Sum(p => -p * Math.Log2(p));
}
