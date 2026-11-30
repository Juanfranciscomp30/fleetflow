using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FleetFlow.Modules.Incidents.Infrastructure.Persistence;

/// <summary>Solo para <c>dotnet ef migrations add</c>: no se conecta a ninguna base de datos.</summary>
internal sealed class IncidentsDbContextDesignTimeFactory : IDesignTimeDbContextFactory<IncidentsDbContext>
{
    public IncidentsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<IncidentsDbContext>()
            .UseNpgsql("Host=localhost;Database=fleetflow", npgsql => npgsql.MigrationsHistoryTable(IncidentsModule.MigrationsHistoryTable, IncidentsDbContext.Schema))
            .Options;

        return new IncidentsDbContext(options, new NoTenant());
    }

    private sealed class NoTenant : ITenantContext
    {
        public Guid? TenantId => null;
    }
}
