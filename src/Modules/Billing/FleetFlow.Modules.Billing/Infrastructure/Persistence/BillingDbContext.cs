using FleetFlow.Modules.Billing.Domain;
using FleetFlow.SharedKernel.Messaging;
using FleetFlow.SharedKernel.MultiTenancy;

using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Billing.Infrastructure.Persistence;

/// <summary>DbContext del módulo Billing, en el esquema <c>billing</c> de PostgreSQL. Incluye su Outbox.</summary>
public sealed class BillingDbContext(DbContextOptions<BillingDbContext> options, ITenantContext tenantContext) : DbContext(options)
{
    public const string Schema = "billing";

    private Guid? _tenantOverride;

    internal DbSet<BillingProfile> Profiles => Set<BillingProfile>();

    internal DbSet<Customer> Customers => Set<Customer>();

    internal DbSet<Invoice> Invoices => Set<Invoice>();

    internal DbSet<Quote> Quotes => Set<Quote>();

    internal DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    /// <summary>Empresa con la que filtra el contexto: la fijada a mano (jobs, Outbox) o la del JWT.</summary>
    internal Guid? CurrentTenantId => _tenantOverride ?? tenantContext.TenantId;

    /// <summary>
    /// Fija la empresa fuera de una petición HTTP (job mensual, PDF para el correo).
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
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BillingDbContext).Assembly);
        modelBuilder.AddOutbox();

        // Aislamiento multiempresa: sin empresa en el contexto no se ve nada.
        modelBuilder.Entity<BillingProfile>().HasQueryFilter(p => p.TenantId == CurrentTenantId);
        modelBuilder.Entity<Customer>().HasQueryFilter(c => c.TenantId == CurrentTenantId);
        modelBuilder.Entity<Invoice>().HasQueryFilter(i => i.TenantId == CurrentTenantId);
        modelBuilder.Entity<Quote>().HasQueryFilter(q => q.TenantId == CurrentTenantId);
    }
}
