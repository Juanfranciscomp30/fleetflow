using FleetFlow.Modules.Routes.Application;
using FleetFlow.Modules.Routes.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetFlow.Modules.Routes.Infrastructure.Persistence;

internal sealed class RouteConfiguration : IEntityTypeConfiguration<Route>
{
    public void Configure(EntityTypeBuilder<Route> builder)
    {
        builder.ToTable("routes");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Name).HasMaxLength(RouteValidator.MaxNameLength).IsRequired();
        builder.Property(r => r.NormalizedName).HasMaxLength(RouteValidator.MaxNameLength).IsRequired();

        // Concurrencia optimista con la columna de sistema xmin de PostgreSQL: dos ediciones a la vez → 409.
        builder.Property<uint>("Version").IsRowVersion();

        // Nombre único por empresa entre las rutas activas.
        builder.HasIndex(r => new { r.TenantId, r.NormalizedName })
            .IsUnique()
            .HasFilter("\"DeletedAt\" IS NULL");

        builder.HasMany(r => r.Stops)
            .WithOne()
            .HasForeignKey(s => s.RouteId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Stops).HasField("_stops");
    }
}

internal sealed class StopConfiguration : IEntityTypeConfiguration<Stop>
{
    public void Configure(EntityTypeBuilder<Stop> builder)
    {
        builder.ToTable("route_stops");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Name).HasMaxLength(RouteValidator.MaxNameLength).IsRequired();
        builder.HasIndex(s => new { s.RouteId, s.Order });
    }
}
