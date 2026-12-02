using APIGasoline.Domain.Common;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Models;
using APIGasoline.Domain.Enums;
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

/// <summary>Contexto de auditoría que solo anota lo registrado (en la API lo lee el interceptor de EF).</summary>
internal sealed class AuditoriaEnMemoria : IContextoAuditoria
{
    public Dictionary<Guid, (AccionAuditoria? Accion, string? Motivo)> Registros { get; } = [];

    public void Registrar(Guid entidadId, AccionAuditoria? accion, string? motivo = null)
        => Registros[entidadId] = (accion, motivo);

    public AccionAuditoria? ObtenerAccion(Guid entidadId)
        => Registros.TryGetValue(entidadId, out var r) ? r.Accion : null;

    public string? ObtenerMotivo(Guid entidadId)
        => Registros.TryGetValue(entidadId, out var r) ? r.Motivo : null;
}

/// <summary>Archivos de prueba con la firma correcta (ArchivoValidator revisa los primeros bytes).</summary>
internal static class ArchivosPrueba
{
    public static ArchivoEntrada Jpeg(string nombre = "comprobante.jpg")
    {
        byte[] bytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];
        return new ArchivoEntrada(new MemoryStream(bytes), nombre, "image/jpeg", bytes.Length);
    }
}

/// <summary>Paginación en memoria con las mismas reglas que APaginaAsync (Infrastructure).</summary>
internal static class PaginaEnMemoria
{
    public static PaginaDe<T> De<T>(IEnumerable<T> elementos, Paginacion pagina)
    {
        var lista = elementos.ToList();
        return new PaginaDe<T>(lista.Skip(pagina.Saltar).Take(pagina.TamanoPagina).ToList(), lista.Count, pagina);
    }
}
