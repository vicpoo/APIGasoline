namespace APIGasoline.Application.Features.PuntosRuta.DTOs;

/// <summary>
/// Resultado de registrar un lote: la app puede reintentar el mismo lote sin duplicar puntos.
/// </summary>
/// <param name="EnPausa">Puntos descartados porque caían dentro de una pausa del viaje.</param>
/// <param name="FueraDeVentana">
/// H-03: puntos descartados porque su fecha cae fuera del periodo del viaje (antes del inicio o después del
/// fin, con 5 min de tolerancia). Recibidos = Insertados + Duplicados + EnPausa + FueraDeVentana.
/// </param>
public record LotePuntosRutaResultadoDto(Guid ViajeId, int Recibidos, int Insertados, int Duplicados, int EnPausa = 0, int FueraDeVentana = 0);
