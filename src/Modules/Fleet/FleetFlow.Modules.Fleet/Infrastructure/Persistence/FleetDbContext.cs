using FleetFlow.Modules.Fleet.Domain;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Fleet.Infrastructure.Persistence;

/// <summary>DbContext del módulo Fleet, en el esquema <c>fleet</c> de PostgreSQL.</summary>
public sealed class FleetDbContext(DbContextOptions<FleetDbContext> options, ITenantContext tenantContext) : DbContext(options)
{
    public const string Schema = "fleet";

    public DbSet<Vehicle> Vehicles => Set<Vehicle>();

    internal DbSet<ComplianceDocument> ComplianceDocuments => Set<ComplianceDocument>();

    /// <summary>Lo lee el filtro global en cada consulta (EF Core lo evalúa por instancia de contexto).</summary>
    private Guid? CurrentTenantId => tenantContext.TenantId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FleetDbContext).Assembly);

        // Aislamiento multiempresa + baja lógica. Sin empresa en el contexto no se ve nada.
        modelBuilder.Entity<Vehicle>()
            .HasQueryFilter(v => v.TenantId == CurrentTenantId && v.DeletedAt == null);
        modelBuilder.Entity<ComplianceDocument>()
            .HasQueryFilter(d => d.TenantId == CurrentTenantId && d.DeletedAt == null);
    }
}
