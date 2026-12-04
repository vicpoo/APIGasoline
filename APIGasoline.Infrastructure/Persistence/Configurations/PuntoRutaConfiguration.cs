using APIGasoline.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace APIGasoline.Infrastructure.Persistence.Configurations;

internal sealed class PuntoRutaConfiguration : IEntityTypeConfiguration<PuntoRuta>
{
    public void Configure(EntityTypeBuilder<PuntoRuta> builder)
    {
        builder.ToTable("punto_ruta");

        builder.HasKey(p => p.PuntoRutaId);
        builder.Property(p => p.PuntoRutaId)
            .HasColumnName("punto_ruta_id")
            .ValueGeneratedNever();

        builder.Property(p => p.EmpresaId).HasColumnName("empresa_id").IsRequired();
        builder.Property(p => p.ViajeId).HasColumnName("viaje_id").IsRequired();

        builder.Property(p => p.Latitud)
            .HasColumnName("latitud")
            .HasPrecision(9, 6)
            .IsRequired();

        builder.Property(p => p.Longitud)
            .HasColumnName("longitud")
            .HasPrecision(9, 6)
            .IsRequired();

        builder.Property(p => p.TimestampCaptura)
            .HasColumnName("timestamp_captura")
            .HasColumnType(TiposSql.FechaHora)
            .IsRequired();

        // Hora del servidor en que llegó el punto. Reemplaza a "sincronizado" (v4).
        builder.Property(p => p.FechaRecepcion)
            .HasColumnName("fecha_recepcion")
            .HasColumnType(TiposSql.FechaHora)
            .HasDefaultValueSql(TiposSql.Ahora)
            .ValueGeneratedOnAdd();

        // Datos opcionales del GPS del celular (sirven para limpiar la ruta en el servidor)
        builder.Property(p => p.PrecisionMetros)
            .HasColumnName("precision_metros")
            .HasPrecision(6, 2);

        builder.Property(p => p.Altitud)
            .HasColumnName("altitud")
            .HasPrecision(7, 2);

        builder.Property(p => p.Velocidad)
            .HasColumnName("velocidad")
            .HasPrecision(6, 2);

        builder.HasOne<Empresa>()
            .WithMany()
            .HasForeignKey(p => p.EmpresaId)
            .HasConstraintName("fk_punto_ruta_empresa")
            .OnDelete(DeleteBehavior.Restrict);

        // Cascade: los puntos son parte del viaje; si se borra el viaje, se borra su ruta.
        builder.HasOne<Viaje>()
            .WithMany()
            .HasForeignKey(p => new { p.EmpresaId, p.ViajeId })
            .HasPrincipalKey(v => new { v.EmpresaId, v.ViajeId })
            .HasConstraintName("fk_punto_ruta_viaje")
            .OnDelete(DeleteBehavior.Cascade);

        // H-33: es la tabla con más inserciones, así que lleva solo los índices que se usan. Sin
        // ix_punto_ruta_empresa_id (lo cubre este, que empieza por empresa_id) ni el único
        // (empresa_id, punto_ruta_id) (ninguna tabla apunta a un punto GPS).
        builder.HasIndex(p => new { p.EmpresaId, p.ViajeId })
            .HasDatabaseName("ix_punto_ruta_empresa_id_viaje_id");

        // Para la llave foránea, para leer la ruta ordenada por tiempo y (F010) para que un lote
        // reenviado mientras el primero se guardaba no duplique puntos: un punto por momento de captura
        builder.HasIndex(p => new { p.ViajeId, p.TimestampCaptura })
            .IsUnique()
            .HasDatabaseName("uq_punto_ruta_viaje_id_timestamp_captura");
    }
}
