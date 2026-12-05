using FleetFlow.Modules.Routes.Domain;
using FleetFlow.SharedKernel.Messaging;
using FleetFlow.SharedKernel.MultiTenancy;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace FleetFlow.Modules.Routes.Infrastructure.Persistence;

/// <summary>DbContext del módulo Routes, en el esquema <c>routes</c> de PostgreSQL.</summary>
public sealed class RoutesDbContext(DbContextOptions<RoutesDbContext> options, ITenantContext tenantContext) : DbContext(options)
{
    public const string Schema = "routes";

    public DbSet<Route> Routes => Set<Route>();

    public DbSet<Passenger> Passengers => Set<Passenger>();

    public DbSet<Trip> Trips => Set<Trip>();

    public DbSet<PassengerTrackingLink> TrackingLinks => Set<PassengerTrackingLink>();

    public DbSet<RouteFamilyNotice> FamilyNotices => Set<RouteFamilyNotice>();

    /// <summary>Revisiones de salida (spec 023).</summary>
    public DbSet<TripInspection> TripInspections => Set<TripInspection>();

    internal DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    /// <summary>
    /// Abre una transacción y bloquea la fila de la ruta (<c>SELECT ... FOR UPDATE</c>) hasta que termine.
    /// Todo lo que cambia una ruta, sus pasajeros o sus viajes pasa por aquí, así que las operaciones
    /// simultáneas sobre la misma ruta se ejecutan de una en una y cada una ve lo que guardó la anterior.
    /// </summary>
    internal async Task<IDbContextTransaction> LockRouteAsync(Guid routeId, CancellationToken ct)
    {
        var transaction = await Database.BeginTransactionAsync(ct);
        // Solo rutas de la empresa actual: nadie puede bloquear rutas de otra empresa.
        await Database.ExecuteSqlAsync(
            $"SELECT 1 FROM routes.routes WHERE \"Id\" = {routeId} AND \"TenantId\" = {CurrentTenantId} FOR UPDATE", ct);
        return transaction;
    }

    /// <summary>Lo lee el filtro global en cada consulta (EF Core lo evalúa por instancia de contexto).</summary>
    private Guid? CurrentTenantId => tenantContext.TenantId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RoutesDbContext).Assembly);
        modelBuilder.AddOutbox();

        // Aislamiento multiempresa + baja lógica. Sin empresa en el contexto no se ve nada.
        modelBuilder.Entity<Route>()
            .HasQueryFilter(r => r.TenantId == CurrentTenantId && r.DeletedAt == null);
        modelBuilder.Entity<Passenger>()
            .HasQueryFilter(p => p.TenantId == CurrentTenantId && p.DeletedAt == null);
        modelBuilder.Entity<Trip>()
            .HasQueryFilter(t => t.TenantId == CurrentTenantId);
        modelBuilder.Entity<TripEvent>()
            .HasQueryFilter(e => e.TenantId == CurrentTenantId);
        modelBuilder.Entity<PassengerTrackingLink>()
            .HasQueryFilter(l => l.TenantId == CurrentTenantId);
        modelBuilder.Entity<RouteFamilyNotice>()
            .HasQueryFilter(n => n.TenantId == CurrentTenantId);
        modelBuilder.Entity<TripInspection>()
            .HasQueryFilter(i => i.TenantId == CurrentTenantId);
    }
}