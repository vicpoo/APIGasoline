namespace APIGasoline.Domain.Outbox;

public static class TiposOutbox
{
    public const string NotificacionPush = "notificacion.push";

    /// <summary>
    /// H-04: recalcular la ruta procesada de un viaje ya cerrado (distancia, Douglas-Peucker, polilínea) en
    /// segundo plano, una vez por sincronización y no una vez por cada lote de puntos GPS que llega tarde.
    /// </summary>
    public const string ProcesarRuta = "ruta.procesar";
}
