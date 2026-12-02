namespace APIGasoline.Domain.Outbox;

public static class TiposOutbox
{
    public const string NotificacionPush = "notificacion.push";

    /// <summary>
    /// H-04: recalcular la ruta procesada de un viaje ya cerrado (distancia, Douglas-Peucker, polilínea) en
    /// segundo plano, una vez por sincronización y no una vez por cada lote de puntos GPS que llega tarde.
    /// </summary>
    public const string ProcesarRuta = "ruta.procesar";

    /// <summary>
    /// H-30a: borrar de MinIO un archivo que la BD dejó de usar (foto reemplazada o eliminada, carro borrado).
    /// Se guarda en la misma transacción que el cambio y el worker lo reintenta si MinIO falla, en lugar
    /// de un intento único después del commit que, si fallaba, dejaba el archivo para siempre.
    /// </summary>
    public const string EliminarArchivo = "archivo.eliminar";
}
