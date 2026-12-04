using System.Reflection;
using System.Text.Json.Serialization;

namespace APIGasoline.Architecture.Tests;

/// <summary>
/// H-23: los DTO no mandan al cliente llaves de archivos (Foto... sin "Url") ni tokens de push. Si un DTO
/// necesita la llave para firmar la URL, la lleva con [JsonIgnore].
/// </summary>
public sealed class DtosSinDatosInternosTests
{
    [Fact]
    public void Ningun_DTO_expone_llaves_de_archivos_ni_tokens_de_push()
    {
        var expuestas = Ensamblados.Application.GetTypes()
            .Where(t => t.Namespace?.EndsWith(".DTOs") == true)
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => (Tipo: t, Propiedad: p)))
            .Where(x => EsDatoInterno(x.Propiedad.Name) && x.Propiedad.GetCustomAttribute<JsonIgnoreAttribute>() is null)
            .Select(x => $"{x.Tipo.Name}.{x.Propiedad.Name}")
            .ToList();

        Assert.True(expuestas.Count == 0, $"Exponen datos internos (usa [property: JsonIgnore]): {string.Join(", ", expuestas)}");
    }

    private static bool EsDatoInterno(string nombre)
        => (nombre.StartsWith("Foto") && !nombre.EndsWith("Url") && nombre != "TieneFoto")
           || nombre.Contains("TokenFcm")
           || nombre.Contains("PasswordHash");
}
