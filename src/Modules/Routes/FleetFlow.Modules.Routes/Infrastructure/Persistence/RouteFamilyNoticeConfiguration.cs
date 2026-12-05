using FleetFlow.Modules.Routes.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetFlow.Modules.Routes.Infrastructure.Persistence;

internal sealed class RouteFamilyNoticeConfiguration : IEntityTypeConfiguration<RouteFamilyNotice>
{
    public void Configure(EntityTypeBuilder<RouteFamilyNotice> builder)
    {
        builder.ToTable("route_family_notices");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Message).HasMaxLength(500).IsRequired();

        // Último aviso activo de la ruta (página pública) y avisos de una incidencia (cambio de estado).
        builder.HasIndex(n => new { n.RouteId, n.At });
        builder.HasIndex(n => n.IncidentId);
    }
}