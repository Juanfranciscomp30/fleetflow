using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FleetFlow.Modules.Fleet.Infrastructure.Persistence;

/// <summary>Solo para <c>dotnet ef migrations add</c>: no se conecta a ninguna base de datos.</summary>
internal sealed class FleetDbContextDesignTimeFactory : IDesignTimeDbContextFactory<FleetDbContext>
{
    public FleetDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<FleetDbContext>()
            .UseNpgsql("Host=localhost;Database=fleetflow", npgsql => npgsql.MigrationsHistoryTable(FleetModule.MigrationsHistoryTable, FleetDbContext.Schema))
            .Options;

        return new FleetDbContext(options, new NoTenant());
    }

    private sealed class NoTenant : ITenantContext
    {
        public Guid? TenantId => null;
    }
}
