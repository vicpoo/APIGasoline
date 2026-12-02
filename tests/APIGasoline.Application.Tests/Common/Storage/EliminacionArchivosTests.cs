using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Outbox;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Features.Carros.Commands;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Application.Tests.Features.Auth;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Outbox;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace APIGasoline.Application.Tests.Common.Storage;

/// <summary>
/// H-30a: el archivo que la BD deja de usar se borra por el outbox (en la misma transacción que el cambio
/// y con reintentos), y solo si ninguna fila lo usa.
/// </summary>
public class EliminacionArchivosTests
{
    private static readonly DateTime Ahora = new(2026, 12, 2, 12, 0, 0);

    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly AlmacenamientoEnMemoria _storage = new();
    private readonly ReferenciasFalsas _referencias = new();

    [Fact]
    public async Task Quitar_la_foto_programa_su_borrado_en_el_mismo_guardado()
    {
        var carro = Carro.Crear(Id(1), "Nissan", "NP300", 2023, "Blanco", "DFG-123-A", null, 80m, 15000m, 2026);
        carro.CambiarFotoVehiculo("empresa/1/carro/foto/vieja.jpg");
        _uow.Carros.Carros.Add(carro);

        await new EliminarFotoVehiculoCommandHandler(_uow, new RelojFijo(Ahora))
            .Handle(new EliminarFotoVehiculoCommand(carro.CarroId), CancellationToken.None);

        var mensaje = Assert.Single(_uow.OutboxMensajes.Mensajes);
        Assert.Equal(TiposOutbox.EliminarArchivo, mensaje.Tipo);
        Assert.Equal("empresa/1/carro/foto/vieja.jpg", EliminacionArchivos.LeerLlave(mensaje.Payload));
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task El_worker_borra_el_archivo_que_nadie_usa()
    {
        _storage.Llaves.Add("vieja.jpg");
        var mensaje = await Programar("vieja.jpg");

        await Procesador().ProcesarLoteAsync();

        Assert.DoesNotContain("vieja.jpg", _storage.Llaves);
        Assert.Equal(EstadoOutbox.Enviado, mensaje.Estado);
    }

    [Fact]
    public async Task El_worker_no_borra_un_archivo_que_sigue_en_uso()
    {
        _storage.Llaves.Add("en-uso.jpg");
        _referencias.EnUso.Add("en-uso.jpg");
        var mensaje = await Programar("en-uso.jpg");

        await Procesador().ProcesarLoteAsync();

        Assert.Contains("en-uso.jpg", _storage.Llaves);
        Assert.Equal(EstadoOutbox.Enviado, mensaje.Estado);
        Assert.Contains("sigue en uso", mensaje.UltimoError);
    }

    [Fact]
    public async Task Si_MinIO_falla_el_borrado_se_reintenta_despues()
    {
        var mensaje = await Programar("vieja.jpg");
        var storage = new AlmacenamientoQueFalla();

        await Procesador(storage).ProcesarLoteAsync();

        Assert.Equal(EstadoOutbox.Pendiente, mensaje.Estado);
        Assert.Equal(1, mensaje.Intentos);
    }

    [Fact]
    public async Task Sin_llave_no_se_programa_nada()
    {
        await EliminacionArchivos.ProgramarAsync(_uow, Id(1), Id(2), null, Ahora, CancellationToken.None);

        Assert.Empty(_uow.OutboxMensajes.Mensajes);
    }

    private async Task<OutboxMensaje> Programar(string llave)
    {
        await EliminacionArchivos.ProgramarAsync(_uow, Id(1), Id(2), llave, Ahora.AddMinutes(-1), CancellationToken.None);
        return Assert.Single(_uow.OutboxMensajes.Mensajes);
    }

    private ProcesadorOutbox Procesador(IFileStorageService? storage = null)
        => new(_uow, new PushSinUso(), new RelojFijo(Ahora), new OutboxSettings(),
            new Scope(_referencias, storage ?? _storage), NullLogger<ProcesadorOutbox>.Instance);

    private sealed class ReferenciasFalsas : IReferenciasArchivo
    {
        public HashSet<string> EnUso { get; } = [];

        public Task<bool> EstaReferenciadaAsync(string llave, CancellationToken cancellationToken = default)
            => Task.FromResult(EnUso.Contains(llave));

        public Task<IReadOnlySet<string>> GetLlavesEnUsoAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlySet<string>>(EnUso);
    }

    private sealed class AlmacenamientoQueFalla : IFileStorageService
    {
        public Task SubirAsync(APIGasoline.Application.Common.Models.ArchivoEntrada archivo, string llave, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task EliminarAsync(string llave, CancellationToken cancellationToken = default)
            => throw new APIGasoline.Application.Common.Exceptions.AlmacenamientoException("MinIO no respondió.", new IOException());

        public Task<bool> IntentarEliminarAsync(string? llave) => Task.FromResult(false);

        public Task<string?> ObtenerUrlAsync(string? llave, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
    }

    private sealed class PushSinUso : IPushNotificationService
    {
        public Task<ResultadoPush> EnviarAsync(MensajePush mensaje, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class Scope(IReferenciasArchivo referencias, IFileStorageService storage) : IServiceScopeFactory, IServiceScope, IServiceProvider
    {
        public IServiceScope CreateScope() => this;

        public IServiceProvider ServiceProvider => this;

        public object? GetService(Type serviceType)
            => serviceType == typeof(IReferenciasArchivo) ? referencias
               : serviceType == typeof(IFileStorageService) ? storage
               : null;

        public void Dispose()
        {
        }
    }
}
