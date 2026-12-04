using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace APIGasoline.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PuntoRutaSinIndicesRedundantes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_punto_ruta_empresa_id",
                table: "punto_ruta");

            migrationBuilder.DropIndex(
                name: "uq_punto_ruta_empresa_id_punto_ruta_id",
                table: "punto_ruta");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_punto_ruta_empresa_id",
                table: "punto_ruta",
                column: "empresa_id");

            migrationBuilder.CreateIndex(
                name: "uq_punto_ruta_empresa_id_punto_ruta_id",
                table: "punto_ruta",
                columns: new[] { "empresa_id", "punto_ruta_id" },
                unique: true);
        }
    }
}
