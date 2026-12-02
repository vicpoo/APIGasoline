using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace APIGasoline.Infrastructure.Migrations
{
    /// <inheritdoc />
    /// <summary>
    /// Fase 9: rowversion en viaje, carga_combustible y solicitud_reserva (H-31); índices de consultas
    /// frecuentes (H-33); usuario_rol y rol_privilegio sin borrado en cascada (H-32).
    /// La columna rowversion va sin DEFAULT: SQL Server no admite defaults en rowversion y la llena sola.
    /// </summary>
    public partial class VersionFilaIndicesYBorradoAuditado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_rol_privilegio_privilegio",
                table: "rol_privilegio");

            migrationBuilder.DropForeignKey(
                name: "fk_rol_privilegio_rol",
                table: "rol_privilegio");

            migrationBuilder.DropForeignKey(
                name: "fk_usuario_rol_rol",
                table: "usuario_rol");

            migrationBuilder.DropForeignKey(
                name: "fk_usuario_rol_usuario",
                table: "usuario_rol");

            migrationBuilder.DropIndex(
                name: "ix_viaje_empresa_id_empleado_operador_id",
                table: "viaje");

            migrationBuilder.AddColumn<byte[]>(
                name: "version",
                table: "viaje",
                type: "rowversion",
                rowVersion: true,
                nullable: false);

            migrationBuilder.AddColumn<byte[]>(
                name: "version",
                table: "solicitud_reserva",
                type: "rowversion",
                rowVersion: true,
                nullable: false);

            migrationBuilder.AddColumn<byte[]>(
                name: "version",
                table: "carga_combustible",
                type: "rowversion",
                rowVersion: true,
                nullable: false);

            migrationBuilder.CreateIndex(
                name: "ix_viaje_empresa_id_empleado_operador_id_fecha_inicio",
                table: "viaje",
                columns: new[] { "empresa_id", "empleado_operador_id", "fecha_inicio" });

            migrationBuilder.CreateIndex(
                name: "ix_viaje_empresa_id_estado_fecha_inicio",
                table: "viaje",
                columns: new[] { "empresa_id", "estado", "fecha_inicio" });

            migrationBuilder.CreateIndex(
                name: "ix_solicitud_reserva_empresa_id_estado_fecha_solicitud",
                table: "solicitud_reserva",
                columns: new[] { "empresa_id", "estado", "fecha_solicitud" });

            migrationBuilder.CreateIndex(
                name: "ix_carga_combustible_empresa_id_fecha_carga",
                table: "carga_combustible",
                columns: new[] { "empresa_id", "fecha_carga" });

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_evento_fecha_hora",
                table: "auditoria_evento",
                column: "fecha_hora");

            migrationBuilder.AddForeignKey(
                name: "fk_rol_privilegio_privilegio",
                table: "rol_privilegio",
                column: "privilegio_id",
                principalTable: "privilegio",
                principalColumn: "privilegio_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_rol_privilegio_rol",
                table: "rol_privilegio",
                column: "rol_id",
                principalTable: "rol",
                principalColumn: "rol_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_usuario_rol_rol",
                table: "usuario_rol",
                column: "rol_id",
                principalTable: "rol",
                principalColumn: "rol_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_usuario_rol_usuario",
                table: "usuario_rol",
                column: "usuario_id",
                principalTable: "usuario",
                principalColumn: "usuario_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_rol_privilegio_privilegio",
                table: "rol_privilegio");

            migrationBuilder.DropForeignKey(
                name: "fk_rol_privilegio_rol",
                table: "rol_privilegio");

            migrationBuilder.DropForeignKey(
                name: "fk_usuario_rol_rol",
                table: "usuario_rol");

            migrationBuilder.DropForeignKey(
                name: "fk_usuario_rol_usuario",
                table: "usuario_rol");

            migrationBuilder.DropIndex(
                name: "ix_viaje_empresa_id_empleado_operador_id_fecha_inicio",
                table: "viaje");

            migrationBuilder.DropIndex(
                name: "ix_viaje_empresa_id_estado_fecha_inicio",
                table: "viaje");

            migrationBuilder.DropIndex(
                name: "ix_solicitud_reserva_empresa_id_estado_fecha_solicitud",
                table: "solicitud_reserva");

            migrationBuilder.DropIndex(
                name: "ix_carga_combustible_empresa_id_fecha_carga",
                table: "carga_combustible");

            migrationBuilder.DropIndex(
                name: "ix_auditoria_evento_fecha_hora",
                table: "auditoria_evento");

            migrationBuilder.DropColumn(
                name: "version",
                table: "viaje");

            migrationBuilder.DropColumn(
                name: "version",
                table: "solicitud_reserva");

            migrationBuilder.DropColumn(
                name: "version",
                table: "carga_combustible");

            migrationBuilder.CreateIndex(
                name: "ix_viaje_empresa_id_empleado_operador_id",
                table: "viaje",
                columns: new[] { "empresa_id", "empleado_operador_id" });

            migrationBuilder.AddForeignKey(
                name: "fk_rol_privilegio_privilegio",
                table: "rol_privilegio",
                column: "privilegio_id",
                principalTable: "privilegio",
                principalColumn: "privilegio_id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_rol_privilegio_rol",
                table: "rol_privilegio",
                column: "rol_id",
                principalTable: "rol",
                principalColumn: "rol_id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_usuario_rol_rol",
                table: "usuario_rol",
                column: "rol_id",
                principalTable: "rol",
                principalColumn: "rol_id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_usuario_rol_usuario",
                table: "usuario_rol",
                column: "usuario_id",
                principalTable: "usuario",
                principalColumn: "usuario_id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
