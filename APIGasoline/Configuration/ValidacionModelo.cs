using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Middleware;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace APIGasoline.Configuration;

/// <summary>
/// H-19: la validación automática de [ApiController] ([Required], [Range], JSON inválido, enum desconocido...)
/// responde con el MISMO formato que el resto de los errores: "detail" en español con el primer error,
/// "codigo" = VALIDACION y "errors" con todos los campos (con el nombre que usa el JSON, en camelCase).
/// </summary>
public static class ValidacionModelo
{
    /// <summary>Nombres en camelCase y mensajes en español para la validación y el model binding.</summary>
    public static void Configurar(MvcOptions options)
    {
        // Los campos se nombran como en el JSON ("kilometrajeActual"), no como la propiedad de C#
        options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
        options.ModelMetadataDetailsProviders.Add(new MensajesValidacionEnEspanol());

        var mensajes = options.ModelBindingMessageProvider;
        mensajes.SetMissingBindRequiredValueAccessor(campo => $"Falta el valor de '{campo}'.");
        mensajes.SetMissingKeyOrValueAccessor(() => "Falta un valor.");
        mensajes.SetMissingRequestBodyRequiredValueAccessor(() => "Falta el cuerpo de la solicitud.");
        mensajes.SetValueMustNotBeNullAccessor(valor => $"El valor '{valor}' no es válido.");
        mensajes.SetAttemptedValueIsInvalidAccessor((valor, campo) => $"El valor '{valor}' no es válido para '{campo}'.");
        mensajes.SetNonPropertyAttemptedValueIsInvalidAccessor(valor => $"El valor '{valor}' no es válido.");
        mensajes.SetUnknownValueIsInvalidAccessor(campo => $"El valor de '{campo}' no es válido.");
        mensajes.SetNonPropertyUnknownValueIsInvalidAccessor(() => "El valor no es válido.");
        mensajes.SetValueIsInvalidAccessor(valor => $"El valor '{valor}' no es válido.");
        mensajes.SetValueMustBeANumberAccessor(campo => $"El campo '{campo}' debe ser un número.");
        mensajes.SetNonPropertyValueMustBeANumberAccessor(() => "El valor debe ser un número.");
    }

    /// <summary>
    /// Con los mensajes del lector de JSON apagados (vienen en inglés y describen tipos de .NET),
    /// el error queda sin texto y <see cref="CrearRespuesta"/> pone uno en español con el nombre del campo.
    /// </summary>
    public static void ConfigurarJson(Microsoft.AspNetCore.Mvc.JsonOptions options)
        => options.AllowInputFormatterExceptionMessages = false;

    /// <summary>InvalidModelStateResponseFactory: 400 con el formato de <see cref="RespuestaProblema"/>.</summary>
    public static IActionResult CrearRespuesta(ActionContext context)
    {
        var errores = Errores(context.ModelState);

        var detalle = errores.Count == 0
            ? "Los datos enviados no son válidos."
            : errores.First().Value[0];

        var problema = new ValidationProblemDetails(errores.ToDictionary(e => e.Key, e => e.Value))
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Datos no válidos",
            Detail = detalle
        };
        problema.Extensions["codigo"] = CodigosError.Validacion;

        return new BadRequestObjectResult(problema)
        {
            ContentTypes = { RespuestaProblema.TipoContenido }
        };
    }

    /// <summary>
    /// Errores por campo, con los de formato del JSON primero: cuando el JSON no se pudo leer, ASP.NET
    /// agrega además "el cuerpo es obligatorio", que no es la causa real.
    /// </summary>
    internal static List<KeyValuePair<string, string[]>> Errores(ModelStateDictionary modelState)
    {
        return modelState
            .Where(entrada => entrada.Value is { Errors.Count: > 0 })
            .Select(entrada =>
            {
                var campo = NombreCampo(entrada.Key);
                var mensajes = entrada.Value!.Errors
                    .Select(error => MensajeDe(error, campo))
                    .Distinct()
                    .ToArray();

                var esDeFormato = entrada.Value.Errors.Any(error => error.Exception is not null);
                return (Campo: campo, Mensajes: mensajes, EsDeFormato: esDeFormato);
            })
            .OrderByDescending(e => e.EsDeFormato)
            .GroupBy(e => e.Campo)
            .Select(g => new KeyValuePair<string, string[]>(g.Key, g.SelectMany(e => e.Mensajes).Distinct().ToArray()))
            .ToList();
    }

    /// <summary>"$.puntos[0].latitud" → "puntos[0].latitud"; "$" o vacío → "cuerpo".</summary>
    internal static string NombreCampo(string clave)
    {
        var campo = clave.StartsWith('$') ? clave.TrimStart('$').TrimStart('.') : clave;
        return string.IsNullOrWhiteSpace(campo) ? "cuerpo" : campo;
    }

    private static string MensajeDe(ModelError error, string campo)
    {
        if (!string.IsNullOrWhiteSpace(error.ErrorMessage))
            return error.ErrorMessage;

        // Error del lector de JSON (sintaxis, tipo, enum desconocido): el texto original es de .NET y en inglés
        return campo == "cuerpo"
            ? "El cuerpo de la solicitud no es un JSON válido."
            : $"El campo '{campo}' tiene un valor con formato o tipo no válido.";
    }

    /// <summary>
    /// Pone mensajes en español a los atributos de validación que no traen uno propio. El nombre del campo
    /// va como en el JSON (respeta [JsonPropertyName]); los que ya tienen ErrorMessage no se tocan.
    /// </summary>
    internal sealed class MensajesValidacionEnEspanol : IValidationMetadataProvider
    {
        public void CreateValidationMetadata(ValidationMetadataProviderContext context)
        {
            if (context.Key.Name is null)
                return;

            var esParametro = context.Key.MetadataKind == ModelMetadataKind.Parameter;
            if (!esParametro && context.Key.MetadataKind != ModelMetadataKind.Property)
                return;

            var campo = context.Attributes.OfType<JsonPropertyNameAttribute>().FirstOrDefault()?.Name
                        ?? JsonNamingPolicy.CamelCase.ConvertName(context.Key.Name);

            foreach (var atributo in context.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>())
            {
                if (!TieneMensajePorDefecto(atributo))
                    continue;

                // Un parámetro de la acción (el cuerpo completo) que falta casi siempre es un JSON que no se pudo leer
                var mensaje = esParametro && atributo is RequiredAttribute
                    ? $"Falta '{campo}' o no se pudo leer."
                    : MensajePara(atributo, campo);

                if (mensaje is not null)
                    atributo.ErrorMessage = mensaje;
            }
        }

        /// <summary>
        /// True si el atributo trae el mensaje en inglés de .NET (no uno escrito en el contrato). Algunos
        /// atributos (EmailAddress) ya traen ErrorMessage por defecto, así que se compara con una instancia nueva.
        /// </summary>
        internal static bool TieneMensajePorDefecto(ValidationAttribute atributo)
        {
            if (atributo.ErrorMessageResourceType is not null)
                return false;

            if (atributo.ErrorMessage is null)
                return true;

            return atributo.GetType().GetConstructor(Type.EmptyTypes) is not null
                   && Activator.CreateInstance(atributo.GetType()) is ValidationAttribute nuevo
                   && nuevo.ErrorMessage == atributo.ErrorMessage;
        }

        /// <summary>Plantillas de string.Format: {1} y {2} son los límites del atributo.</summary>
        internal static string? MensajePara(ValidationAttribute atributo, string campo) => atributo switch
        {
            RequiredAttribute => $"El campo '{campo}' es obligatorio.",
            StringLengthAttribute { MinimumLength: > 0 } => $"El campo '{campo}' debe tener entre {{2}} y {{1}} caracteres.",
            StringLengthAttribute => $"El campo '{campo}' admite como máximo {{1}} caracteres.",
            RangeAttribute => $"El campo '{campo}' debe estar entre {{1}} y {{2}}.",
            EmailAddressAttribute => $"El campo '{campo}' no es un correo electrónico válido.",
            MaxLengthAttribute => $"El campo '{campo}' admite como máximo {{1}} elementos o caracteres.",
            MinLengthAttribute => $"El campo '{campo}' requiere al menos {{1}} elementos o caracteres.",
            RegularExpressionAttribute => $"El campo '{campo}' no tiene el formato esperado.",
            _ => null
        };
    }
}
