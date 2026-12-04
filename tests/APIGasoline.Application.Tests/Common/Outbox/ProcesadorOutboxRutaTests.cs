using System.Text.Json;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Outbox;
using APIGasoline.Application.Features.RutasProcesadas.Commands;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Application.Tests.Features.Auth;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Outbox;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace APIGasoline.Application.Tests.Common.Outbox;

/// <summary>H-04: el worker del outbox recalcula la ruta programada por los lotes GPS tardíos.</summary>
public class ProcesadorOutboxRutaTests
{
    private static readonly DateTime Ahora = new(2026, 11, 20, 12, 0, 0);

    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly EnviadorFalso _enviador = new();

    [Fact]
    public async Task Un_mensaje_de_ruta_manda_ProcesarRutaViajeCommand_y_queda_enviado()
    {
        var mensaje = Mensaje(Id(10));

        await Procesador().ProcesarLoteAsync();

        var comando = Assert.IsType<ProcesarRutaViajeCommand>(Assert.Single(_enviador.Enviados));
        Assert.Equal(Id(10), comando.ViajeId);
        Assert.Equal(EstadoOutbox.Enviado, mensaje.Estado);
    }

    [Fact]
    public async Task Un_viaje_que_ya_no_existe_no_se_reintenta()
    {
        var mensaje = Mensaje(Id(10));
        _enviador.Lanzar = new NotFoundException("No existe el viaje.");

        await Procesador().ProcesarLoteAsync();

        Assert.Equal(EstadoOutbox.Enviado, mensaje.Estado);
        Assert.Contains("Sin recalcular", mensaje.UltimoError);
    }

    [Fact]
    public async Task Un_error_inesperado_se_reintenta_despues()
    {
        var mensaje = Mensaje(Id(10));
        _enviador.Lanzar = new InvalidOperationException("La BD no respondió.");

        await Procesador().ProcesarLoteAsync();

        Assert.Equal(EstadoOutbox.Pendiente, mensaje.Estado);
        Assert.Equal(1, mensaje.Intentos);
        Assert.True(mensaje.ProximoIntento > Ahora);
    }

    [Fact]
    public async Task Un_mensaje_programado_para_despues_todavia_no_se_toma()
    {
        _uow.OutboxMensajes.Mensajes.Add(OutboxMensaje.Crear(Id(1), TiposOutbox.ProcesarRuta, Id(10),
            JsonSerializer.Serialize(new { ViajeId = Id(10) }), Ahora, Ahora.AddSeconds(15)));

        var procesados = await Procesador().ProcesarLoteAsync();

        Assert.Equal(0, procesados);
        Assert.Empty(_enviador.Enviados);
    }

    private OutboxMensaje Mensaje(Guid viajeId)
    {
        var mensaje = OutboxMensaje.Crear(Id(1), TiposOutbox.ProcesarRuta, viajeId,
            JsonSerializer.Serialize(new { ViajeId = viajeId }), Ahora.AddMinutes(-1));
        _uow.OutboxMensajes.Mensajes.Add(mensaje);
        return mensaje;
    }

    private ProcesadorOutbox Procesador()
    {
        return new ProcesadorOutbox(
            _uow,
            new PushSinUso(),
            new RelojFijo(Ahora),
            new OutboxSettings(),
            new ScopeConEnviador(_enviador),
            NullLogger<ProcesadorOutbox>.Instance);
    }

    private sealed class EnviadorFalso : ISender
    {
        public List<object> Enviados { get; } = [];

        public Exception? Lanzar { get; set; }

        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            Enviados.Add(request);
            return Lanzar is null ? Task.FromResult(default(TResponse)!) : Task.FromException<TResponse>(Lanzar);
        }

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest
            => throw new NotSupportedException();

        public Task<object?> Send(object request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    /// <summary>Un scope de DI que solo resuelve el ISender falso.</summary>
    private sealed class ScopeConEnviador(ISender enviador) : IServiceScopeFactory, IServiceScope, IServiceProvider
    {
        public IServiceScope CreateScope() => this;

        public IServiceProvider ServiceProvider => this;

        public object? GetService(Type serviceType) => serviceType == typeof(ISender) ? enviador : null;

        public void Dispose()
        {
        }
    }

    private sealed class PushSinUso : IPushNotificationService
    {
        public Task<ResultadoPush> EnviarAsync(MensajePush mensaje, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
