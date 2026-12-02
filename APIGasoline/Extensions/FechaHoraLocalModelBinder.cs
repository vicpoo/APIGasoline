using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Binders;

namespace APIGasoline.Extensions;

/// <summary>
/// H-09: todas las fechas que no vienen en el cuerpo JSON (formulario, query, ruta, encabezados) pasan
/// por aquí. El binder de ASP.NET Core convierte a UTC las que traen zona ("2026-11-03T12:30:00-06:00"
/// llega como 18:30 UTC); este binder las deja en la hora local del servidor, igual que el JSON
/// (<see cref="FechaHoraLocalJsonConverter"/>). Antes cada [FromForm] tenía que acordarse de llamar a
/// AHoraLocal(); ahora no hace falta.
/// </summary>
public sealed class FechaHoraLocalModelBinder : IModelBinder
{
    private readonly IModelBinder _interno;

    public FechaHoraLocalModelBinder(IModelBinder interno) => _interno = interno;

    public async Task BindModelAsync(ModelBindingContext bindingContext)
    {
        await _interno.BindModelAsync(bindingContext);

        if (bindingContext.Result is { IsModelSet: true, Model: DateTime fecha })
            bindingContext.Result = ModelBindingResult.Success(fecha.AHoraLocal());
    }
}

/// <summary>Registra <see cref="FechaHoraLocalModelBinder"/> para DateTime y DateTime?.</summary>
public sealed class FechaHoraLocalModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        if (context.Metadata.UnderlyingOrModelType != typeof(DateTime))
            return null;

        var loggers = context.Services.GetRequiredService<ILoggerFactory>();
        return new FechaHoraLocalModelBinder(new SimpleTypeModelBinder(context.Metadata.ModelType, loggers));
    }
}
