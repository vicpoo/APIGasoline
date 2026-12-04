namespace APIGasoline.Architecture.Tests;

/// <summary>
/// H-26: Infrastructure es interna salvo lo que la API necesita para arrancar (registro de dependencias,
/// configuración, el DbContext para /salud y las clases que traducen errores de SQL Server). Las pruebas
/// ven lo interno con InternalsVisibleTo. Un tipo público nuevo debe agregarse aquí a propósito.
/// </summary>
public sealed class SuperficieInfrastructureTests
{
    private static readonly HashSet<string> PublicosPermitidos =
    [
        "DependencyInjection",
        "AppDbContext",
        "IHostPeticionActual",
        "Interbloqueo",
        "ViolacionUnicidad",
        "JwtSettings",
        "MinioSettings",
        "PushSettings",
        "FirebasePushSettings",
        "RetencionSettings",
    ];

    [Fact]
    public void Infrastructure_solo_expone_lo_que_usa_la_API()
    {
        var publicos = Ensamblados.Infrastructure.GetExportedTypes()
            .Where(t => t.Namespace?.Contains(".Migrations") != true && !t.IsNested)
            .Select(t => t.Name)
            .Where(n => !PublicosPermitidos.Contains(n))
            .ToList();

        Assert.True(publicos.Count == 0, $"Tipos públicos nuevos en Infrastructure (hazlos internal o agrégalos a la lista): {string.Join(", ", publicos)}");
    }
}
