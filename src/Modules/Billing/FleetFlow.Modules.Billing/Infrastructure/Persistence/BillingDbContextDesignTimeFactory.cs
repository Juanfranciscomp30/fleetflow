using FleetFlow.SharedKernel.MultiTenancy;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FleetFlow.Modules.Billing.Infrastructure.Persistence;

/// <summary>Solo para <c>dotnet ef migrations add</c>: no se conecta a ninguna base de datos.</summary>
internal sealed class BillingDbContextDesignTimeFactory : IDesignTimeDbContextFactory<BillingDbContext>
{
    public BillingDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<BillingDbContext>()
            .UseNpgsql("Host=localhost;Database=fleetflow", npgsql => npgsql.MigrationsHistoryTable(BillingModule.MigrationsHistoryTable, BillingDbContext.Schema))
            .Options;

        return new BillingDbContext(options, new NoTenant());
    }

    private sealed class NoTenant : ITenantContext
    {
        public Guid? TenantId => null;
    }
}
