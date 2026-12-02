using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using System.Collections.Concurrent;
using APIGasoline.Application.Common.Models;
using Microsoft.Extensions.Logging;
using Minio;
using Minio.DataModel.Args;

namespace APIGasoline.Infrastructure.Storage;

/// <summary>
/// Implementación de <see cref="IFileStorageService"/> con MinIO (compatible con S3).
/// Es la única clase del proyecto que conoce el SDK de MinIO.
/// </summary>
internal sealed class MinioFileStorageService : IFileStorageService
{
    private readonly IMinioClient _client;        // operaciones (subir, borrar) -> Endpoint interno
    // Solo firman URLs (no hacen llamadas de red). Uno por endpoint público: con PublicEndpoint = "auto"
    // puede haber varios (localhost, 10.0.2.2, IP de la PC...).
    private readonly ConcurrentDictionary<string, IMinioClient> _clientesPublicos = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// A003: con "auto" el host sale del encabezado Host, que manda el cliente. Sin tope, cambiar el Host
    /// en cada petición crearía un cliente nuevo cada vez y la memoria crecería sin fin. Con uso normal
    /// hay 2 o 3 hosts (IP pública, localhost, emulador); pasado el tope se firma con el endpoint fijo.
    /// </summary>
    public const int MaxClientesPublicos = 16;
    private readonly IHostPeticionActual? _hostPeticion;
    private readonly MinioSettings _settings;
    private readonly ILogger<MinioFileStorageService> _logger;

    public MinioFileStorageService(MinioSettings settings, ILogger<MinioFileStorageService> logger, IHostPeticionActual? hostPeticion = null)
    {
        _settings = settings;
        _logger = logger;
        _hostPeticion = hostPeticion;
        _client = CrearCliente(settings.Endpoint, settings.UseSsl);
    }

    public async Task SubirAsync(ArchivoEntrada archivo, string llave, CancellationToken cancellationToken = default)
    {
        if (archivo.Contenido.CanSeek)
            archivo.Contenido.Position = 0;

        var args = new PutObjectArgs()
            .WithBucket(_settings.Bucket)
            .WithObject(llave)
            .WithStreamData(archivo.Contenido)
            .WithObjectSize(archivo.Tamano)
            .WithContentType(archivo.ContentType);

        try
        {
            await _client.PutObjectAsync(args, cancellationToken);
            _logger.LogInformation("Archivo subido a MinIO: {Llave} ({Tamano} bytes)", llave, archivo.Tamano);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "No se pudo subir el archivo {Llave} a MinIO.", llave);
            throw new AlmacenamientoException("No se pudo guardar el archivo. Intenta de nuevo más tarde.", ex);
        }
    }

    public async Task EliminarAsync(string llave, CancellationToken cancellationToken = default)
    {
        var args = new RemoveObjectArgs()
            .WithBucket(_settings.Bucket)
            .WithObject(llave);

        try
        {
            await _client.RemoveObjectAsync(args, cancellationToken);
            _logger.LogInformation("Archivo eliminado de MinIO: {Llave}", llave);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "No se pudo eliminar el archivo {Llave} de MinIO.", llave);
            throw new AlmacenamientoException("No se pudo eliminar el archivo. Intenta de nuevo más tarde.", ex);
        }
    }

    public async Task<bool> IntentarEliminarAsync(string? llave)
    {
        if (string.IsNullOrWhiteSpace(llave))
            return false;

        try
        {
            await EliminarAsync(llave, CancellationToken.None);
            return true;
        }
        catch (Exception ex)
        {
            // Queda un archivo huérfano en el bucket, pero la BD está consistente
            _logger.LogWarning(ex, "Archivo huérfano en MinIO (no se pudo limpiar): {Llave}", llave);
            return false;
        }
    }

    public async Task<string?> ObtenerUrlAsync(string? llave, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(llave))
            return null;

        var args = new PresignedGetObjectArgs()
            .WithBucket(_settings.Bucket)
            .WithObject(llave)
            .WithExpiry(_settings.UrlExpiracionMinutos * 60);

        try
        {
            // La firma incluye el host: se firma con el mismo host al que el cliente va a pedir la foto
            var endpoint = _settings.EndpointPublicoPara(_hostPeticion?.Host);
            return await ClientePublico(endpoint).PresignedGetObjectAsync(args);
        }
        catch (Exception ex)
        {
            // Una URL que no se pudo firmar no debe tumbar la consulta completa
            _logger.LogWarning(ex, "No se pudo generar la URL del archivo {Llave}.", llave);
            return null;
        }
    }

    private IMinioClient ClientePublico(string endpoint)
    {
        if (_clientesPublicos.TryGetValue(endpoint, out var cliente))
            return cliente;

        if (_clientesPublicos.Count >= MaxClientesPublicos)
        {
            _logger.LogWarning(
                "Se alcanzó el tope de {Tope} hosts distintos para firmar URLs; se usa el endpoint fijo en vez de {Endpoint}. " +
                "Fija Minio__PublicEndpoint en producción.", MaxClientesPublicos, endpoint);

            return _clientesPublicos.GetOrAdd(_settings.EndpointPublicoEfectivo, CrearClientePublico);
        }

        return _clientesPublicos.GetOrAdd(endpoint, CrearClientePublico);
    }

    private IMinioClient CrearClientePublico(string endpoint) => CrearCliente(endpoint, _settings.PublicUseSslEfectivo);

    private IMinioClient CrearCliente(string endpoint, bool ssl)
        => new MinioClient()
            .WithEndpoint(endpoint)
            .WithCredentials(_settings.AccessKey, _settings.SecretKey)
            .WithRegion(_settings.Region)
            .WithSSL(ssl)
            .Build();

    /// <summary>
    /// H-30a: llaves del bucket con su fecha de modificación (para la conciliación contra la BD).
    /// </summary>
    public async IAsyncEnumerable<(string Llave, DateTime? Modificado)> ListarAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var args = new ListObjectsArgs().WithBucket(_settings.Bucket).WithRecursive(true);

        await foreach (var objeto in _client.ListObjectsEnumAsync(args, cancellationToken))
        {
            if (!objeto.IsDir)
                yield return (objeto.Key, objeto.LastModifiedDateTime);
        }
    }
}
