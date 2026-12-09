# Prácticas de pruebas (.NET)

Guía de referencia para configurar y escribir pruebas unitarias en proyectos .NET. Pensada para copiarse a otro repositorio.

## 1. Alcance

Las pruebas apuntan a lógica **pura y determinista**: calculadores, resolvers, planners, políticas y reglas que reciben datos y devuelven un resultado. Por eso no requieren mocks, base de datos ni red.

- Para que algo sea testeable, se extrae como clase o función pura, separada de EF Core, HTTP, hosted services y reloj del sistema.
- La regla vive en un componente puro (`ReglaActivacion.Evaluar(...)`); la consulta a BD o la orquestación quedan fuera de las pruebas unitarias.
- Si se necesita cubrir orquestación, repositorios o controllers, es una decisión aparte (pruebas de integración) y no se mezcla con este esquema.

## 2. Estructura de proyectos

- Un proyecto de pruebas por proyecto de producción, en `tests/`, con el nombre `<Proyecto>.Tests`.
  - `src/MiApp.Application` → `tests/MiApp.Application.Tests`
- Cada proyecto de pruebas referencia únicamente el proyecto que prueba (y lo que realmente necesite de forma directa).
- El árbol de carpetas refleja el del código bajo prueba:
  `MiApp.Application/Features/Pedidos/Hashing/CalculadorHash.cs` → `tests/MiApp.Application.Tests/Features/Pedidos/Hashing/CalculadorHashTests.cs`
- Los proyectos de prueba se incluyen en la solución, en una carpeta `/tests/`.

## 3. Stack

| Paquete | Versión | Uso |
|---------|---------|-----|
| `Microsoft.NET.Test.Sdk` | 17.14.1 | Host de ejecución |
| `xunit` | 2.9.3 | Framework y aserciones (`Assert.*`) |
| `xunit.runner.visualstudio` | 3.1.4 | Descubrimiento desde `dotnet test` e IDEs |
| `coverlet.collector` | 6.0.4 | Cobertura |

Sin librerías de mocking (Moq, NSubstitute), de aserciones (FluentAssertions, Shouldly), de datos (Bogus), ni `EF Core InMemory`/Testcontainers. Agregar cualquiera es una decisión explícita: versión fija y registro en este documento.

### Plantilla de `.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <IsPackable>false</IsPackable>
    <IsTestProject>true</IsTestProject>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
    <PackageReference Include="xunit" Version="2.9.3" />
    <PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" />
    <PackageReference Include="coverlet.collector" Version="6.0.4" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\..\src\MiApp.Application\MiApp.Application.csproj" />
  </ItemGroup>

</Project>
```

Ajustar `TargetFramework` al de los proyectos de producción.

Si el proyecto de pruebas solo depende de proyectos que no usan feeds privados, se puede añadir un `nuget.config` propio que limpie las fuentes y use solo `nuget.org`. Evita restores lentos o fallidos por credenciales que esas pruebas no necesitan.

## 4. Ejecución

```bash
dotnet test tests/MiApp.Application.Tests/MiApp.Application.Tests.csproj

# Una clase o un caso concreto
dotnet test tests/MiApp.Application.Tests --filter "FullyQualifiedName~CalculadorHashTests"
```

## 5. Nombres

- Clase: `<Unidad>Tests`, `public class`, sin herencia ni fixtures.
- Un archivo por clase; el nombre del archivo coincide con la clase.
- Namespace *file-scoped*, igual a la ruta: `MiApp.Application.Tests.Features.Pedidos.Hashing`.
- Método: `Escenario_ResultadoEsperado`, con el nombre de la operación como prefijo cuando aporta claridad. Deben leerse como una frase.
  - `Calcular_PagosEnDistintoOrden_ProduceMismoHash`
  - `Evaluar_SistemaInactivo_DevuelveSistemaInactivo`
  - `MensualDiaFijo_Dia31_SeClampeaAlUltimoDiaEnMesCorto`
- Idioma de los nombres: el del dominio del equipo (aquí, español), de forma consistente en todo el proyecto.
- Dentro de una clase larga, agrupar con comentarios de sección (`// --- Diaria ---`).

## 6. Estructura de cada prueba

- Arrange / Act / Assert implícito, separado por líneas en blanco. Sin comentarios `// Arrange`.
- Un comportamiento por prueba; varias aserciones solo si verifican el mismo resultado.
- `var` para variables locales.
- Aserciones nativas de xunit: `Assert.Equal`, `NotEqual`, `True`, `False`, `Null`, `NotNull`, `Contains`, `All`, `Throws<T>`.
- Comparar excepciones por tipo y, si el mensaje es parte del contrato, por su contenido.

```csharp
[Fact]
public void Calcular_CambioDeMonto_ProduceHashDistinto()
{
    var hashBase = CalculadorHash.Calcular(ConstruirOperacion(monto: 1200m));
    var hashModificado = CalculadorHash.Calcular(ConstruirOperacion(monto: 1201m));

    Assert.NotEqual(hashBase, hashModificado);
}
```

## 7. Datos parametrizados

- `[Theory]` + `[InlineData]` para variar parámetros simples (primitivos, enums, booleanos).
- Un comentario al lado del `InlineData` cuando el caso no es obvio.
- No usar `MemberData`/`ClassData` salvo que los datos no puedan expresarse como constantes.

```csharp
[Theory]
[InlineData(6, 7)]
[InlineData(0, 2)]  // mínimo 1 + 1
[InlineData(12, 13)]
public void Backfill_EsPlazoMas1ConMinimo1(int plazo, int esperado)
{
    Assert.Equal(esperado, Backfill.Calcular(plazo));
}
```

## 8. Datos de prueba

- Métodos privados `static` que construyen el objeto con valores por defecto válidos y parámetros opcionales. Cada prueba solo pasa lo que varía.
- Constantes compartidas como `private static readonly`.
- GUID legibles y repetidos (`11111111-1111-1111-1111-111111111111`), o constantes del dominio cuando existan.
- Sin datos aleatorios: las pruebas deben ser reproducibles.

```csharp
private static Operacion ConstruirOperacion(
    decimal monto = 1200m,
    string claveActividad = "VEH",
    string? metadataJson = null)
    => new() { Monto = monto, ClaveActividad = claveActividad, MetadataJson = metadataJson };
```

## 9. Tiempo y zonas horarias

- Nunca `DateTime.Now` ni `DateTime.UtcNow` en una prueba ni dentro de la lógica bajo prueba. El "ahora" entra como parámetro.
- Fechas explícitas y en UTC: `new DateTime(2026, 9, 15, 12, 0, 0, DateTimeKind.Utc)`.
- Si la lógica depende de una zona horaria de negocio, fijarla en una constante y convertir a hora local al hacer la aserción, para no acoplar la prueba a un offset concreto.
- Incluir casos de borde de calendario: fin de mes, febrero bisiesto y no bisiesto, cruce de año, cambios de horario si aplican.

## 10. Documentación en el código

- Cada clase de prueba lleva un `<summary>` con qué regla cubre y, si existe, la referencia a la decisión o sección de diseño que la origina.
- Los comentarios explican el *porqué* de un caso (p. ej. "ya pasó la ocurrencia del día 14 19:00"), no traducen la aserción.

```csharp
/// <summary>
/// Pruebas del criterio due + catch-up (§5.4): programación diaria 19:00, zona America/Mexico_City.
/// </summary>
public class CadenciaDueEvaluatorTests
```

## 11. Pruebas de escenario

Además de las pruebas por unidad, se permiten clases de escenarios que **componen componentes reales** (sin sustituirlos) para verificar criterios de aceptación de punta a punta de la lógica pura: idempotencia, precedencia, recencia, cancelación. Se agrupan en una clase propia (`<Funcionalidad>EscenariosTests`) y cada escenario se encabeza con un comentario de sección.

## 12. Convenciones menores

- Alias `using X = Ns.X;` cuando un tipo colisiona con un namespace.
- No declarar `using System;` ni `System.Collections.Generic` si `ImplicitUsings` está habilitado.
- Sin lógica condicional (`if`, bucles con efectos) en las pruebas; un `foreach` para recorrer un enum completo con una aserción simple es aceptable.
- Si una prueba necesita demasiado armado, es señal de que la unidad bajo prueba tiene demasiadas responsabilidades.

## 13. Lista de verificación para una prueba nueva

1. ¿Está en el proyecto y carpeta que reflejan el código probado?
2. ¿El nombre se lee como `Escenario_ResultadoEsperado`?
3. ¿Es determinista (sin reloj, azar, red ni BD)?
4. ¿Los datos salen de un método de construcción con valores por defecto?
5. ¿Prueba un solo comportamiento?
6. ¿La clase tiene `<summary>` con la regla y su referencia?
