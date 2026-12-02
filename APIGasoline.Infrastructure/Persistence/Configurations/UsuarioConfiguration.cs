using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace APIGasoline.Infrastructure.Persistence.Configurations;

internal sealed class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.ToTable("usuario");

        builder.HasKey(u => u.UsuarioId);
        builder.Property(u => u.UsuarioId)
            .HasColumnName("usuario_id")
            .ValueGeneratedNever();

        builder.Property(u => u.Email)
            .HasColumnName("email")
            .HasMaxLength(Usuario.EmailMaxLength)
            .IsRequired();

        builder.HasIndex(u => u.Email)
            .IsUnique()
            .HasDatabaseName("uq_usuario_email");

        builder.Property(u => u.PasswordHash)
            .HasColumnName("password_hash")
            .HasMaxLength(Usuario.PasswordHashMaxLength)
            .IsRequired();

        builder.Property(u => u.Estado)
            .HasColumnName("estado")
            .EsEnum("activo", "inactivo")
            .HasConversion(
                v => v.ToString().ToLowerInvariant(),
                v => Enum.Parse<EstadoUsuario>(v, true))
            .HasDefaultValueSql("'activo'")
            .ValueGeneratedNever()
            .IsRequired();

        // La BD la llena al insertar; EF la lee de vuelta y nunca la envía.
        builder.Property(u => u.FechaRegistro)
            .HasColumnName("fecha_registro")
            .HasColumnType(TiposSql.FechaHora)
            .HasDefaultValueSql(TiposSql.Ahora)
            .ValueGeneratedOnAdd();

        // Empresa dueña de la cuenta (null = plataforma o sin asignar). Ver AppDbContext: filtro por empresa.
        builder.Property(u => u.EmpresaId)
            .HasColumnName("empresa_id");

        builder.HasOne<Empresa>()
            .WithMany()
            .HasForeignKey(u => u.EmpresaId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_usuario_empresa");

        builder.HasIndex(u => u.EmpresaId)
            .HasDatabaseName("ix_usuario_empresa_id");

        // Propiedad calculada en el dominio, no es columna
        builder.Ignore(u => u.EstaActivo);
    }
}
