using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Outbox;
using APIGasoline.Application.Features.RutasProcesadas.Common;
using APIGasoline.Application.Features.PuntosRuta.Common;
using APIGasoline.Application.Features.Viajes.Common;
using APIGasoline.Application.Features.PuntosRuta.DTOs;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Application.Features.CargasCombustible.Notifications;
using APIGasoline.Application.Common.Messaging;
using MediatR;
using APIGasoline.Application.Features.RutasProcesadas.Notifications;

namespace APIGasoline.Application.Features.PuntosRuta.Commands;

/// <summary>
/// Registra varios puntos GPS de un viaje en una sola llamada.
/// - La empresa se toma del viaje (no se confía en la app).
/// - Es idempotente: los puntos con un timestamp ya registrado para el viaje se ignoran,
///   así la app puede reenviar un lote si se cortó la conexión. Si el mismo lote llega dos veces
///   al mismo tiempo, el índice único (viaje, timestamp) frena el segundo y aquí se vuelve a
///   filtrar contra lo ya guardado (F010): responde como reintento, sin duplicar.
///   Si SQL Server elige esta petición como víctima de un interbloqueo (1205) también se vuelve a
///   leer y a intentar (N001). Si después de varios intentos sigue chocando responde 503 para que
///   la app lo reintente sola (antes respondía 500).
/// - Todo el lote se guarda en un solo SaveChanges. Un punto con coordenadas inválidas rechaza el lote (400):
///   es un error de la app. En cambio, un punto con fecha FUERA del periodo del viaje (H-03) solo se descarta
///   y se cuenta en FueraDeVentana: pasa cuando un supervisor cierra el viaje mientras el teléfono sigue
///   grabando sin red, o con el reloj del teléfono adelantado; los demás puntos del lote no se pierden.
/// - Los puntos que caen dentro de una pausa del viaje se descartan (la app apaga el GPS en pausa;
///   esto es solo la red de seguridad para que la ruta no cuente el tiempo detenido).
/// - Costo por lote (H-04): para deduplicar se leen solo los puntos del viaje en el rango de fechas del lote
///   (no toda la ruta). Si el viaje ya está cerrado, el recálculo de la ruta se programa en el outbox y se
///   guarda junto con los puntos; el worker lo corre una vez para todos los lotes de la sincronización.
/// </summary>
public sealed record RegistrarLotePuntosRutaCommand(
    Guid ViajeId,
    IReadOnlyList<PuntoRutaNuevoDto> Puntos) : ICommand<LotePuntosRutaResultadoDto>;

internal sealed class RegistrarLotePuntosRutaCommandHandler : ICommandHandler<RegistrarLotePuntosRutaCommand, LotePuntosRutaResultadoDto>
{
    public const int MaxPuntosPorLote = 1000;

    /// <summary>Intentos de guardar el lote si choca con otra petición simultánea (duplicado o interbloqueo).</summary>
    public const int MaxIntentosGuardar = 4;

    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _dateTime;
    private readonly IPublisher _publisher;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IEsperaReintentos _espera;
    private readonly OutboxSettings _outbox;

    public RegistrarLotePuntosRutaCommandHandler(
        IUnitOfWork unitOfWork,
        IDateTimeProvider dateTime,
        IPublisher publisher,
        IUsuarioActual usuarioActual,
        IEsperaReintentos espera,
        OutboxSettings outbox)
    {
        _unitOfWork = unitOfWork;
        _dateTime = dateTime;
        _publisher = publisher;
        _usuarioActual = usuarioActual;
        _espera = espera;
        _outbox = outbox;
    }

    public async Task<LotePuntosRutaResultadoDto> Handle(RegistrarLotePuntosRutaCommand request, CancellationToken cancellationToken)
    {
        if (request.Puntos.Count == 0)
            throw new BadRequestException("El lote no contiene puntos.");

        if (request.Puntos.Count > MaxPuntosPorLote)
            throw new BadRequestException($"Un lote no puede tener más de {MaxPuntosPorLote} puntos.");

        var viaje = await _unitOfWork.Viajes.GetByIdAsync(request.ViajeId, cancellationToken)
            ?? throw new NotFoundException($"No existe un viaje con el id {request.ViajeId}.");

        // Solo el operador del viaje manda su GPS (o un supervisor con viaje.corregir_cerrado)
        await AccesoViaje.ValidarOperadorAsync(_usuarioActual, viaje, cancellationToken);

        var ahora = _dateTime.UtcNow;
        var puntos = new List<PuntoRuta>();
        var fueraDeVentana = 0;

        foreach (var punto in request.Puntos)
        {
            // El dominio valida coordenadas y normaliza el timestamp
            var puntoRuta = PuntoRuta.Crear(
                viaje.EmpresaId,
                viaje.ViajeId,
                punto.Latitud,
                punto.Longitud,
                punto.TimestampCaptura,
                punto.PrecisionMetros,
                punto.Altitud,
                punto.Velocidad);

            // Los puntos deben caer dentro del periodo del viaje (con tolerancia); los demás se descartan
            if (!VentanaViaje.Contiene(puntoRuta.TimestampCaptura, viaje.FechaInicio, viaje.FechaFin, ahora))
            {
                fueraDeVentana++;
                continue;
            }

            puntos.Add(puntoRuta);
        }

        var pausas = await _unitOfWork.ViajePausas.GetByViajesAsync([viaje.ViajeId], cancellationToken);
        var fueraDePausa = puntos.Where(p => !pausas.Any(pausa => pausa.Contiene(p.TimestampCaptura))).ToList();
        var enPausa = puntos.Count - fueraDePausa.Count;

        // Puntos que llegan después de cerrar el viaje (sincronización offline): con el worker del outbox
        // encendido, la ruta se recalcula en segundo plano, una vez por sincronización (H-04)
        var programarRuta = !viaje.EstaEnCurso && _outbox.Habilitado;

        var nuevos = await GuardarNuevosAsync(viaje, fueraDePausa, programarRuta, ahora, cancellationToken);

        if (nuevos.Count > 0)
        {
            // Sin worker (pruebas, herramientas): se recalcula aquí mismo, como antes
            if (!viaje.EstaEnCurso && !programarRuta)
                await _publisher.Publish(new RutaViajeModificadaNotification(viaje.ViajeId), cancellationToken);
            // Viaje en curso: con los puntos nuevos se pueden ubicar cargas que llegaron sin GPS
            else if (viaje.EstaEnCurso)
                await _publisher.Publish(new UbicacionCargasPendienteNotification(viaje.ViajeId), cancellationToken);
        }

        return new LotePuntosRutaResultadoDto(
            viaje.ViajeId,
            request.Puntos.Count,
            nuevos.Count,
            puntos.Count - nuevos.Count - enPausa,
            enPausa,
            fueraDeVentana);
    }

    /// <summary>
    /// Guarda los puntos que todavía no existen. Si choca con otra petición en el mismo instante
    /// (índice único o interbloqueo de SQL Server), vuelve a leer y lo intenta otra vez solo con los
    /// que siguen faltando. Entre intentos espera un poco más cada vez para no volver a chocar.
    /// </summary>
    private async Task<IReadOnlyList<PuntoRuta>> GuardarNuevosAsync(
        Viaje viaje,
        IReadOnlyList<PuntoRuta> candidatos,
        bool programarRuta,
        DateTime ahora,
        CancellationToken cancellationToken)
    {
        if (candidatos.Count == 0)
            return [];

        // H-04: solo hace falta saber qué hay guardado en el rango del lote
        var desde = candidatos.Min(p => p.TimestampCaptura);
        var hasta = candidatos.Max(p => p.TimestampCaptura);

        for (var intento = 1; intento <= MaxIntentosGuardar; intento++)
        {
            var existentes = await _unitOfWork.PuntosRuta.GetTimestampsByViajeAsync(viaje.ViajeId, desde, hasta, cancellationToken);
            var nuevos = DeduplicadorPuntosRuta.FiltrarNuevos(candidatos, existentes);

            if (nuevos.Count == 0)
                return nuevos;

            await _unitOfWork.PuntosRuta.AddRangeAsync(nuevos, cancellationToken);

            // El recálculo se programa en el mismo guardado: si los puntos no se guardan, tampoco él
            if (programarRuta)
                await ProgramacionRuta.ProgramarAsync(_unitOfWork, viaje, ahora, _outbox, cancellationToken);

            if (await _unitOfWork.SaveChangesSalvoConcurrenciaAsync(cancellationToken))
                return nuevos;

            if (intento < MaxIntentosGuardar)
                await _espera.EsperarAsync(intento + 1, cancellationToken);
        }

        throw new ReintentarMasTardeException(
            "El lote de puntos chocó con otro envío simultáneo del mismo viaje. Vuelve a intentarlo en unos segundos.");
    }
}
