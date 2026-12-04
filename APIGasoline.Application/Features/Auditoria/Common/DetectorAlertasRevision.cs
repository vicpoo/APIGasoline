using APIGasoline.Application.Features.Auditoria.DTOs;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.ReadModels;

namespace APIGasoline.Application.Features.Auditoria.Common;

/// <summary>
/// Calcula las observaciones de la revisión de combustible a partir de los datos existentes.
/// No guarda nada: las alertas se calculan cada vez que se consulta.
/// </summary>
internal static class DetectorAlertasRevision
{
    /// <summary>Dos cargas iguales separadas por menos de esto se consideran posible duplicado.</summary>
    public static readonly TimeSpan VentanaDuplicado = TimeSpan.FromMinutes(10);

    private const string EntidadViaje = "viaje";
    private const string EntidadCarga = "carga_combustible";

    public static IReadOnlyList<AlertaRevisionDto> Detectar(
        IReadOnlyList<ViajeRevision> viajes,
        IReadOnlyList<CargaRevision> cargas,
        IReadOnlyDictionary<Guid, CarroRevision> carros,
        IReadOnlyDictionary<Guid, decimal> kilometrajeAnteriorPorCarro)
    {
        var viajesPorId = viajes.ToDictionary(v => v.ViajeId);

        return DetectarEnViajes(viajes, carros, kilometrajeAnteriorPorCarro)
            .Concat(DetectarEnCargas(cargas, viajesPorId, carros))
            .Concat(DetectarDuplicados(cargas, viajesPorId, carros))
            .OrderByDescending(a => a.Fecha)
            .ThenBy(a => a.Tipo)
            .ToList();
    }

    /// <summary>
    /// Por carro y en orden de inicio: kilometraje final menor al inicial, salto contra el viaje anterior,
    /// diferencia contra el GPS, corrección posterior e interrupción.
    /// </summary>
    private static IEnumerable<AlertaRevisionDto> DetectarEnViajes(
        IReadOnlyList<ViajeRevision> viajes,
        IReadOnlyDictionary<Guid, CarroRevision> carros,
        IReadOnlyDictionary<Guid, decimal> kilometrajeAnteriorPorCarro)
    {
        foreach (var grupo in viajes.GroupBy(v => v.CarroId))
        {
            decimal? kilometrajeAnterior = kilometrajeAnteriorPorCarro.TryGetValue(grupo.Key, out var km) ? km : null;

            foreach (var viaje in grupo.OrderBy(v => v.FechaInicio))
            {
                AlertaRevisionDto AlertaViaje(TipoAlertaRevision tipo, string descripcion)
                    => new(tipo, descripcion, EntidadViaje, viaje.ViajeId, viaje.ViajeId, viaje.CarroId, Placas(carros, viaje.CarroId), viaje.FechaInicio);

                if (viaje.KilometrajeFinal is { } final && final < viaje.KilometrajeInicial)
                {
                    yield return AlertaViaje(TipoAlertaRevision.KilometrajeInconsistente,
                        $"El kilometraje final ({final:N2}) es menor que el inicial ({viaje.KilometrajeInicial:N2}).");
                }

                if (kilometrajeAnterior is { } anterior && viaje.KilometrajeInicial != anterior)
                {
                    yield return AlertaViaje(TipoAlertaRevision.KilometrajeInconsistente,
                        $"El viaje empieza con {viaje.KilometrajeInicial:N2} km, pero el viaje anterior del carro terminó con {anterior:N2} km.");
                }

                if (viaje.AlertaKilometraje is true)
                {
                    yield return AlertaViaje(TipoAlertaRevision.KilometrajeContraGps,
                        $"El odómetro difiere de la ruta GPS por {viaje.DiferenciaKm:N2} km ({viaje.DiferenciaPorcentaje:N2} %).");
                }

                if (viaje.Corregido)
                    yield return AlertaViaje(TipoAlertaRevision.RegistroCorregido, "El kilometraje del viaje se corrigió después de registrarse.");

                if (viaje.Estado == EstadoViaje.Interrumpido)
                {
                    yield return AlertaViaje(TipoAlertaRevision.ViajeInterrumpido,
                        $"El viaje se interrumpió. Motivo: {viaje.MotivoInterrupcion ?? "sin motivo"}.");
                }

                // Si el viaje no tiene kilometraje final, la continuidad se revisa contra el último conocido
                if (viaje.KilometrajeFinal is not null)
                    kilometrajeAnterior = viaje.KilometrajeFinal;
            }
        }
    }

    /// <summary>Por carga: comprobante pendiente, corrección posterior y litros por encima del tanque.</summary>
    private static IEnumerable<AlertaRevisionDto> DetectarEnCargas(
        IReadOnlyList<CargaRevision> cargas,
        IReadOnlyDictionary<Guid, ViajeRevision> viajesPorId,
        IReadOnlyDictionary<Guid, CarroRevision> carros)
    {
        foreach (var carga in cargas)
        {
            if (!viajesPorId.TryGetValue(carga.ViajeId, out var viaje))
                continue;

            AlertaRevisionDto AlertaCarga(TipoAlertaRevision tipo, string descripcion)
                => new(tipo, descripcion, EntidadCarga, carga.CargaCombustibleId, carga.ViajeId, viaje.CarroId, Placas(carros, viaje.CarroId), carga.FechaCarga);

            if (carga.FechaSubidaComprobante is null)
                yield return AlertaCarga(TipoAlertaRevision.ComprobantePendiente, "La carga no tiene comprobante disponible en el servidor.");

            if (carga.Corregido)
                yield return AlertaCarga(TipoAlertaRevision.RegistroCorregido, "La carga se corrigió después de registrarse.");

            if (carros.TryGetValue(viaje.CarroId, out var carro) && carro.CapacidadTanque is { } capacidad && carga.Litros > capacidad)
            {
                yield return AlertaCarga(TipoAlertaRevision.CargaInusual,
                    $"Se registraron {carga.Litros:N2} L, pero el tanque es de {capacidad:N2} L.");
            }
        }
    }

    /// <summary>Posibles duplicados: mismo viaje, mismos litros y monto, con pocos minutos de diferencia.</summary>
    private static IEnumerable<AlertaRevisionDto> DetectarDuplicados(
        IReadOnlyList<CargaRevision> cargas,
        IReadOnlyDictionary<Guid, ViajeRevision> viajesPorId,
        IReadOnlyDictionary<Guid, CarroRevision> carros)
    {
        foreach (var grupo in cargas.GroupBy(c => (c.ViajeId, c.Litros, c.Monto)))
        {
            var ordenadas = grupo.OrderBy(c => c.FechaCarga).ToList();

            for (var i = 1; i < ordenadas.Count; i++)
            {
                var carga = ordenadas[i];

                if (carga.FechaCarga - ordenadas[i - 1].FechaCarga > VentanaDuplicado)
                    continue;

                if (!viajesPorId.TryGetValue(carga.ViajeId, out var viaje))
                    continue;

                yield return new AlertaRevisionDto(
                    TipoAlertaRevision.PosibleDuplicado,
                    $"Hay otra carga de {carga.Litros:N2} L en el mismo viaje con menos de {VentanaDuplicado.TotalMinutes:N0} minutos de diferencia.",
                    EntidadCarga,
                    carga.CargaCombustibleId,
                    carga.ViajeId,
                    viaje.CarroId,
                    Placas(carros, viaje.CarroId),
                    carga.FechaCarga);
            }
        }
    }

    private static string? Placas(IReadOnlyDictionary<Guid, CarroRevision> carros, Guid carroId)
        => carros.TryGetValue(carroId, out var carro) ? carro.Placas : null;
}
