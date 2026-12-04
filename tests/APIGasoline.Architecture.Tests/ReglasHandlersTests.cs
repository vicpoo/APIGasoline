using System.Reflection;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace APIGasoline.Architecture.Tests;

/// <summary>
/// H-29: reglas que antes solo estaban en la revisión de código.
/// - Application no lee el reloj del sistema ni espera "a mano": usa IDateTimeProvider e IEsperaReintentos,
///   así las pruebas controlan el tiempo y no se quedan esperando.
/// - Application no usa números aleatorios propios (Random) ni decide por el nombre de un tipo.
/// - Un handler con muchas dependencias está haciendo varias cosas: se divide. H-12: los repositorios y la
///   unidad de trabajo se cuentan aparte (recibir solo los repositorios que usa es lo deseado, no un exceso).
/// - Los controladores son sealed (nadie hereda de ellos ni sobreescribe sus acciones).
/// Las transacciones manuales ya no se pueden abrir: IUnidadDeTrabajo solo expone EjecutarEnTransaccionAsync (H-28).
/// </summary>
public sealed class ReglasHandlersTests
{
    /// <summary>Más de esto en el constructor de un handler es señal de que hay que partirlo (H-13).</summary>
    public const int MaximoDependenciasPorHandler = 7;

    /// <summary>H-12: repositorios como máximo en un handler; más es señal de que hace varias cosas.</summary>
    public const int MaximoRepositoriosPorHandler = 6;

    private static readonly (Type Tipo, string Miembro, string Usar)[] Prohibidos =
    [
        (typeof(DateTime), "get_Now", nameof(IDateTimeProvider)),
        (typeof(DateTime), "get_UtcNow", nameof(IDateTimeProvider)),
        (typeof(DateTime), "get_Today", nameof(IDateTimeProvider)),
        (typeof(DateTimeOffset), "get_Now", nameof(IDateTimeProvider)),
        (typeof(DateTimeOffset), "get_UtcNow", nameof(IDateTimeProvider)),
        (typeof(Task), nameof(Task.Delay), nameof(IEsperaReintentos)),
        (typeof(Thread), nameof(Thread.Sleep), nameof(IEsperaReintentos)),
        (typeof(Random), ".ctor", "un servicio inyectado"),
        (typeof(Random), "get_Shared", "un servicio inyectado"),
        (typeof(Type), "get_Name", "nameof o el tipo mismo"),
        (typeof(Type), "get_FullName", "nameof o el tipo mismo"),
    ];

    public static TheoryData<string> TiposDeApplication => new(Ensamblados.TiposDeApplication.Select(Ensamblados.Nombre));

    [Theory]
    [MemberData(nameof(TiposDeApplication))]
    public void Application_no_usa_reloj_esperas_azar_ni_nombres_de_tipos(string nombre)
    {
        var tipo = Ensamblados.Application.GetType(nombre, throwOnError: true)!;

        var usos = UsosProhibidos(tipo).ToList();

        Assert.True(usos.Count == 0, $"{tipo.Name} usa {string.Join("; ", usos)}.");
    }

    /// <summary>Control: si el lector de IL dejara de ver las llamadas, la prueba de arriba pasaría sin revisar nada.</summary>
    [Fact]
    public void Control_se_detecta_un_uso_prohibido()
    {
        var usos = UsosProhibidos(typeof(EjemploProhibido)).ToList();

        Assert.Contains(usos, u => u.StartsWith("DateTime.get_Now"));
        Assert.Contains(usos, u => u.StartsWith("Task.Delay"));
    }

    [Fact]
    public void Los_handlers_no_tienen_demasiadas_dependencias()
        => CommandsYQueriesTests.SinViolaciones(Ensamblados.Handlers,
            h => h.GetConstructors().Any(c => c.GetParameters().Count(p => !EsAccesoADatos(p.ParameterType)) > MaximoDependenciasPorHandler),
            $"recibe más de {MaximoDependenciasPorHandler} servicios (sin contar repositorios): divídelo en pasos o servicios");

    [Fact]
    public void Los_handlers_no_usan_demasiados_repositorios()
        => CommandsYQueriesTests.SinViolaciones(Ensamblados.Handlers,
            h => h.GetConstructors().Any(c => c.GetParameters().Count(p => EsRepositorio(p.ParameterType)) > MaximoRepositoriosPorHandler),
            $"recibe más de {MaximoRepositoriosPorHandler} repositorios: divídelo en pasos o servicios");

    /// <summary>Interfaces de repositorio del dominio (ICarroRepository, IViajeRepository...).</summary>
    private static bool EsRepositorio(Type tipo)
        => tipo.IsInterface && tipo.Namespace == typeof(IUnitOfWork).Namespace && tipo.Name.EndsWith("Repository", StringComparison.Ordinal);

    private static bool EsAccesoADatos(Type tipo)
        => EsRepositorio(tipo) || tipo == typeof(IUnidadDeTrabajo) || tipo == typeof(IUnitOfWork);

    [Fact]
    public void Los_controladores_son_sealed()
        => CommandsYQueriesTests.SinViolaciones(
            Ensamblados.Api.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t)).ToList(),
            c => !c.IsSealed,
            "debe ser sealed");

    private static IEnumerable<string> UsosProhibidos(Type tipo)
        => LectorIL.MiembrosUsados(tipo)
            .Select(uso => uso.Miembro)
            .OfType<MethodBase>()
            .Select(m => Prohibidos.FirstOrDefault(p => p.Tipo == m.DeclaringType && p.Miembro == m.Name))
            .Where(p => p.Tipo is not null)
            .Select(p => $"{p.Tipo.Name}.{p.Miembro} (usa {p.Usar})")
            .Distinct();

    private static class EjemploProhibido
    {
        public static async Task<DateTime> Esperar()
        {
            await Task.Delay(1);
            return DateTime.Now;
        }
    }
}
