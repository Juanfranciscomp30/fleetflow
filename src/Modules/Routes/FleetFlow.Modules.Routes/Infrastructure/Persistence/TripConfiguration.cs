using FleetFlow.Modules.Routes.Application;
using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.Modules.Routes.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetFlow.Modules.Routes.Infrastructure.Persistence;

internal sealed class PassengerConfiguration : IEntityTypeConfiguration<Passenger>
{
    public void Configure(EntityTypeBuilder<Passenger> builder)
    {
        builder.ToTable("passengers");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.FullName).HasMaxLength(PassengerService.MaxNameLength).IsRequired();
        builder.Property(p => p.FamilyEmail).HasMaxLength(PassengerService.MaxEmailLength);
        builder.Ignore(p => p.FirstName);
        builder.HasIndex(p => new { p.TenantId, p.RouteId });
        builder.HasIndex(p => p.StopId);
    }
}

internal sealed class TripConfiguration : IEntityTypeConfiguration<Trip>
{
    public void Configure(EntityTypeBuilder<Trip> builder)
    {
        builder.ToTable("trips");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Status).HasMaxLength(20).IsRequired();
        builder.Property(t => t.LastPositionSource).HasMaxLength(20);
        builder.Ignore(t => t.IsInProgress);

        // Como mucho un viaje en curso por ruta.
        builder.HasIndex(t => t.RouteId)
            .IsUnique()
            .HasFilter($"\"Status\" = '{TripStatuses.InProgress}'");
        builder.HasIndex(t => new { t.TenantId, t.Status });

        builder.HasMany(t => t.Events)
            .WithOne()
            .HasForeignKey(e => e.TripId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(t => t.Events).HasField("_events");

        builder.OwnsMany(t => t.Passengers, passenger =>
        {
            passenger.ToTable("trip_passengers");
            passenger.WithOwner().HasForeignKey("TripId");
            passenger.HasKey("TripId", nameof(TripPassenger.PassengerId));
            passenger.Property(p => p.FullName).HasMaxLength(PassengerService.MaxNameLength).IsRequired();
        });
        builder.Navigation(t => t.Passengers).HasField("_passengers");
    }
}

internal sealed class TripEventConfiguration : IEntityTypeConfiguration<TripEvent>
{
    public void Configure(EntityTypeBuilder<TripEvent> builder)
    {
        builder.ToTable("trip_events");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Kind).HasMaxLength(20).IsRequired();
        builder.HasIndex(e => new { e.TripId, e.PassengerId });
    }
}

internal sealed class PassengerTrackingLinkConfiguration : IEntityTypeConfiguration<PassengerTrackingLink>
{
    public void Configure(EntityTypeBuilder<PassengerTrackingLink> builder)
    {
        builder.ToTable("passenger_tracking_links");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.TokenHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(l => l.TokenHash).IsUnique();
        builder.Ignore(l => l.ExpiresOn);

        // Como mucho un enlace activo por pasajero (spec 021).
        builder.HasIndex(l => l.PassengerId).IsUnique().HasFilter("\"RevokedAt\" IS NULL");
    }
}

internal sealed class TripInspectionConfiguration : IEntityTypeConfiguration<TripInspection>
{
    public void Configure(EntityTypeBuilder<TripInspection> builder)
    {
        builder.ToTable("trip_inspections");
        builder.HasKey(i => i.TripId);
        builder.Ignore(i => i.HasFailures);
        builder.HasIndex(i => i.TenantId);

        builder.HasOne<Trip>()
            .WithOne()
            .HasForeignKey<TripInspection>(i => i.TripId)
            .OnDelete(DeleteBehavior.Cascade);

        // Los 8 puntos en una columna jsonb: siempre se leen y escriben juntos.
        builder.OwnsMany(i => i.Items, item =>
        {
            item.ToJson("Items");
            item.Property(p => p.Key).HasMaxLength(40);
            item.Property(p => p.Note).HasMaxLength(InspectionItems.MaxNoteLength);
        });
        builder.Navigation(i => i.Items).HasField("_items");
    }
}
