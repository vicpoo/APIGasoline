using APIGasoline.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace APIGasoline.Infrastructure.Migrations
{
    /// <summary>
    /// H-09: las fechas pasan de la hora local del servidor (centro de México) a UTC.
    /// Suma 6 horas a las 42 columnas datetime2 de las 21 tablas. Es exacto para todos los datos: México no
    /// tiene horario de verano desde octubre de 2022 y la base empezó en 2026, así que la hora local siempre
    /// fue UTC-6. Las columnas date (periodo de una revisión) son días de calendario y no cambian.
    /// - Todas las columnas de una tabla van en el mismo UPDATE: las reglas entre columnas (fin después del
    ///   inicio) y los índices únicos nunca ven una fila a medio mover.
    /// - Las tablas tienen Row-Level Security: primero la conexión debe ver todas las empresas (MigracionesTests).
    /// - Los defaults SYSDATETIME() → SYSUTCDATETIME() van en la migración siguiente, generada por dotnet ef.
    /// - No se tocan los JSON guardados (valores de auditoria_evento, payload de outbox_mensaje): son copias de
    ///   lo que había en ese momento, con la hora local de entonces.
    /// Hecha a mano (sin .Designer.cs): solo mueve datos, el modelo no cambia. Las tablas y columnas van
    /// escritas aquí porque una migración ya aplicada no debe cambiar si cambia el código.
    /// </summary>
    [DbContext(typeof(AppDbContext))]
    [Migration("20261202220000_FechasEnUtc")]
    public partial class FechasEnUtc : Migration
    {
        private const int HorasDeMexicoAUtc = 6;

        private static readonly Dictionary<string, string[]> ColumnasPorTabla = new()
        {
            ["auditoria_evento"] = ["fecha_hora"],
            ["cambio_estatus_carro"] = ["fecha_cambio", "fecha_recepcion"],
            ["carga_combustible"] = ["fecha_carga", "fecha_recepcion", "fecha_subida_comprobante"],
            ["carro"] = ["fecha_alta", "fecha_baja", "fecha_edicion"],
            ["centro_costo"] = ["fecha_registro"],
            ["corporativo"] = ["fecha_registro"],
            ["corporativo_division"] = ["fecha_registro"],
            ["dispositivo_empleado"] = ["fecha_registro", "fecha_ultimo_uso"],
            ["division"] = ["fecha_registro"],
            ["empleado"] = ["fecha_alta", "fecha_carga_licencia"],
            ["empresa"] = ["fecha_registro"],
            ["notificacion"] = ["fecha_envio"],
            ["outbox_mensaje"] = ["fecha_creacion", "fecha_procesado", "proximo_intento"],
            ["punto_ruta"] = ["fecha_recepcion", "timestamp_captura"],
            ["revision_auditoria"] = ["fecha_cierre", "fecha_revision"],
            ["ruta_procesada"] = ["fecha_proceso"],
            ["sesion_usuario"] = ["expira_absoluta_en", "expira_en", "fecha_creacion", "fecha_revocacion", "fecha_rotacion", "fecha_ultimo_uso"],
            ["solicitud_reserva"] = ["fecha_liberacion", "fecha_resolucion", "fecha_solicitud"],
            ["usuario"] = ["fecha_registro"],
            ["viaje"] = ["fecha_fin", "fecha_inicio", "fecha_recepcion"],
            ["viaje_pausa"] = ["fecha_fin", "fecha_inicio"],
        };

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => Mover(migrationBuilder, HorasDeMexicoAUtc);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => Mover(migrationBuilder, -HorasDeMexicoAUtc);

        private static void Mover(MigrationBuilder migrationBuilder, int horas)
        {
            // Row-Level Security: esta conexión debe ver (y poder escribir) todas las empresas
            Ejecutar(migrationBuilder, "EXEC sys.sp_set_session_context @key = N'apigasoline.ve_todas', @value = 1;");

            foreach (var (tabla, columnas) in ColumnasPorTabla)
            {
                var asignaciones = string.Join(", ", columnas.Select(c => $"[{c}] = DATEADD(HOUR, {horas}, [{c}])"));
                Ejecutar(migrationBuilder, $"UPDATE dbo.[{tabla}] SET {asignaciones};");
            }
        }

        /// <summary>Cada sentencia en su propio EXEC (en migraciones.sql todo va en un solo lote).</summary>
        private static void Ejecutar(MigrationBuilder migrationBuilder, string sql)
            => migrationBuilder.Sql($"EXEC(N'{sql.Replace("'", "''")}');");
    }
}
