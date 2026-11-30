using FleetFlow.Modules.Routes.Domain;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Routes.Infrastructure.Persistence;

/// <summary>DbContext del módulo Routes, en el esquema <c>routes</c> de PostgreSQL.</summary>
public sealed class RoutesDbContext(DbContextOptions<RoutesDbContext> options, ITenantContext tenantContext) : DbContext(options)
{
    public const string Schema = "routes";

    public DbSet<Route> Routes => Set<Route>();

    /// <summary>Lo lee el filtro global en cada consulta (EF Core lo evalúa por instancia de contexto).</summary>
    private Guid? CurrentTenantId => tenantContext.TenantId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RoutesDbContext).Assembly);

        // Aislamiento multiempresa + baja lógica. Sin empresa en el contexto no se ve nada.
        modelBuilder.Entity<Route>()
            .HasQueryFilter(r => r.TenantId == CurrentTenantId && r.DeletedAt == null);
    }
}
