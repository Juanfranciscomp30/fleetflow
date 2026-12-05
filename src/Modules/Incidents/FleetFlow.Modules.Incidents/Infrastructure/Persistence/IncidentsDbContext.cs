using FleetFlow.Modules.Incidents.Domain;
using FleetFlow.Modules.Incidents.Infrastructure.Outbox;
using FleetFlow.SharedKernel.MultiTenancy;

using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Incidents.Infrastructure.Persistence;

/// <summary>DbContext del módulo Incidents, en el esquema <c>incidents</c> de PostgreSQL.</summary>
public sealed class IncidentsDbContext(DbContextOptions<IncidentsDbContext> options, ITenantContext tenantContext) : DbContext(options)
{
    public const string Schema = "incidents";

    public DbSet<Incident> Incidents => Set<Incident>();

    public DbSet<IncidentFamilyNotice> FamilyNotices => Set<IncidentFamilyNotice>();

    internal DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    /// <summary>Lo lee el filtro global en cada consulta (EF Core lo evalúa por instancia de contexto).</summary>
    private Guid? CurrentTenantId => tenantContext.TenantId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IncidentsDbContext).Assembly);

        // Aislamiento multiempresa. Sin empresa en el contexto no se ve nada.
        modelBuilder.Entity<Incident>().HasQueryFilter(i => i.TenantId == CurrentTenantId);
        modelBuilder.Entity<IncidentFamilyNotice>().HasQueryFilter(n => n.TenantId == CurrentTenantId);
    }
}