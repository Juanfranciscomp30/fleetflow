using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FleetFlow.Modules.Tenants.Infrastructure;

/// <summary>Solo para <c>dotnet ef migrations</c>: construye el contexto sin host ni base de datos real.</summary>
internal sealed class TenantsDesignTimeDbContextFactory : IDesignTimeDbContextFactory<TenantsDbContext>
{
    public TenantsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TenantsDbContext>()
            .UseNpgsql("Host=localhost;Database=fleetflow-design", npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", TenantsDbContext.Schema))
            .Options;
        return new TenantsDbContext(options, new NoTenant());
    }

    private sealed class NoTenant : ITenantContext
    {
        public Guid? TenantId => null;
    }
}
