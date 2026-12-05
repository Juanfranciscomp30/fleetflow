using FleetFlow.Modules.Fleet.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetFlow.Modules.Fleet.Infrastructure.Persistence;

internal sealed class ComplianceDocumentConfiguration : IEntityTypeConfiguration<ComplianceDocument>
{
    public void Configure(EntityTypeBuilder<ComplianceDocument> builder)
    {
        builder.ToTable("compliance_documents", t => t.HasCheckConstraint(
            "ck_compliance_documents_one_holder",
            "(\"VehicleId\" IS NULL) <> (\"DriverUserId\" IS NULL)"));
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Type).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(d => d.Reference).HasMaxLength(ComplianceDocument.ReferenceMaxLength);

        // Como mucho un documento activo por tipo y titular (vehículo o conductor). Uno dado de baja no cuenta.
        builder.HasIndex(d => new { d.TenantId, d.Type, d.VehicleId })
            .IsUnique()
            .HasFilter("\"DeletedAt\" IS NULL AND \"VehicleId\" IS NOT NULL")
            .HasDatabaseName("ux_compliance_documents_vehicle_type");
        builder.HasIndex(d => new { d.TenantId, d.Type, d.DriverUserId })
            .IsUnique()
            .HasFilter("\"DeletedAt\" IS NULL AND \"DriverUserId\" IS NOT NULL")
            .HasDatabaseName("ux_compliance_documents_driver_type");

        // El job diario busca por fecha de caducidad.
        builder.HasIndex(d => d.ExpiresOn).HasFilter("\"DeletedAt\" IS NULL");
    }
}
