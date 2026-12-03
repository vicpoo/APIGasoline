using APIGasoline.Application.Common.Fechas;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Binders;

namespace APIGasoline.Extensions;

/// <summary>
/// H-09: todas las fechas que no vienen en el cuerpo JSON (formulario, query, ruta, encabezados) pasan por
/// aquí y quedan en UTC, igual que el JSON (<see cref="FechaJsonConverter"/>): con zona se respeta; sin zona
/// se toma como hora de México ("desde=2026-11-01" es la medianoche en México, 06:00 UTC).
/// </summary>
public sealed class FechaModelBinder : IModelBinder
{
    private readonly IModelBinder _interno;

    public FechaModelBinder(IModelBinder interno) => _interno = interno;

    public async Task BindModelAsync(ModelBindingContext bindingContext)
    {
        await _interno.BindModelAsync(bindingContext);

        if (bindingContext.Result is { IsModelSet: true, Model: DateTime fecha })
            bindingContext.Result = ModelBindingResult.Success(ZonaNegocio.DeLocalAUtc(fecha));
    }
}

/// <summary>Registra <see cref="FechaModelBinder"/> para DateTime y DateTime?.</summary>
public sealed class FechaModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        if (context.Metadata.UnderlyingOrModelType != typeof(DateTime))
            return null;

        var loggers = context.Services.GetRequiredService<ILoggerFactory>();
        return new FechaModelBinder(new SimpleTypeModelBinder(context.Metadata.ModelType, loggers));
    }
}
