using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Models;
using AutoMapper;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;

namespace APIGasoline.Application.Tests.EnMemoria;

/// <summary>AutoMapper con los perfiles reales de Application (los mismos que valida MapeosTests).</summary>
internal static class MapeadorReal
{
    public static IMapper Crear()
        => new MapperConfiguration(cfg => cfg.AddMaps(typeof(DependencyInjection).Assembly), NullLoggerFactory.Instance)
            .CreateMapper();
}

/// <summary>Almacenamiento sin MinIO: guarda las llaves subidas y firma URLs falsas.</summary>
internal sealed class AlmacenamientoEnMemoria : IFileStorageService
{
    public HashSet<string> Llaves { get; } = [];

    public Task SubirAsync(ArchivoEntrada archivo, string llave, CancellationToken cancellationToken = default)
    {
        Llaves.Add(llave);
        return Task.CompletedTask;
    }

    public Task EliminarAsync(string llave, CancellationToken cancellationToken = default)
    {
        Llaves.Remove(llave);
        return Task.CompletedTask;
    }

    public Task<bool> IntentarEliminarAsync(string? llave)
        => Task.FromResult(llave is not null && Llaves.Remove(llave));

    public Task<string?> ObtenerUrlAsync(string? llave, CancellationToken cancellationToken = default)
        => Task.FromResult(llave is null ? null : $"https://almacenamiento.falso/{llave}");
}

/// <summary>Publicador de MediatR que solo anota las notificaciones (no ejecuta handlers).</summary>
internal sealed class PublicadorEnMemoria : IPublisher
{
    public List<object> Publicadas { get; } = [];

    public Task Publish(object notification, CancellationToken cancellationToken = default)
    {
        Publicadas.Add(notification);
        return Task.CompletedTask;
    }

    public Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
        where TNotification : INotification
    {
        Publicadas.Add(notification);
        return Task.CompletedTask;
    }
}
