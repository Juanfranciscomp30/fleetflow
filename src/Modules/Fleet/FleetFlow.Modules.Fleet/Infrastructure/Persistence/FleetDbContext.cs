using FleetFlow.Modules.Fleet.Domain;
using FleetFlow.SharedKernel.Messaging;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Fleet.Infrastructure.Persistence;

/// <summary>DbContext del módulo Fleet, en el esquema <c>fleet</c> de PostgreSQL. Incluye su Outbox (spec 022).</summary>
public sealed class FleetDbContext(DbContextOptions<FleetDbContext> options, ITenantContext tenantContext) : DbContext(options)
{
    public const string Schema = "fleet";

    private Guid? _tenantOverride;

    public DbSet<Vehicle> Vehicles => Set<Vehicle>();

    internal DbSet<ComplianceDocument> ComplianceDocuments => Set<ComplianceDocument>();

    internal DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    /// <summary>Lo lee el filtro global en cada consulta: la empresa fijada a mano (job de avisos) o la del JWT.</summary>
    private Guid? CurrentTenantId => _tenantOverride ?? tenantContext.TenantId;

    /// <summary>
    /// Fija la empresa fuera de una petición HTTP (job diario de caducidades).
    /// Nunca permite cambiar la empresa que ya trae el usuario autenticado.
    /// </summary>
    internal void UseTenant(Guid tenantId)
    {
        if (tenantContext.TenantId is { } current && current != tenantId)
        {
            throw new InvalidOperationException("La petición ya pertenece a otra empresa.");
        }

        _tenantOverride = tenantId;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FleetDbContext).Assembly);
        modelBuilder.AddOutbox();

        // Aislamiento multiempresa + baja lógica. Sin empresa en el contexto no se ve nada.
        modelBuilder.Entity<Vehicle>()
            .HasQueryFilter(v => v.TenantId == CurrentTenantId && v.DeletedAt == null);
        modelBuilder.Entity<ComplianceDocument>()
            .HasQueryFilter(d => d.TenantId == CurrentTenantId && d.DeletedAt == null);
    }
}
