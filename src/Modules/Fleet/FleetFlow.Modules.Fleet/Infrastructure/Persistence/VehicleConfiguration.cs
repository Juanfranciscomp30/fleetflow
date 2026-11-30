using FleetFlow.Modules.Fleet.Application;
using FleetFlow.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetFlow.Modules.Fleet.Infrastructure.Persistence;

internal sealed class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.ToTable("vehicles");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.Plate).HasMaxLength(Plate.MaxLength).IsRequired();
        builder.Property(v => v.Brand).HasMaxLength(VehicleValidator.MaxTextLength).IsRequired();
        builder.Property(v => v.Model).HasMaxLength(VehicleValidator.MaxTextLength).IsRequired();

        // Matrícula única por empresa entre los vehículos activos: una matrícula dada de baja se puede reutilizar.
        builder.HasIndex(v => new { v.TenantId, v.Plate })
            .IsUnique()
            .HasFilter("\"DeletedAt\" IS NULL");
    }
}
