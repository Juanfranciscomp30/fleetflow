using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FleetFlow.Modules.Routes.Infrastructure.Persistence;

/// <summary>Solo para <c>dotnet ef migrations add</c>: no se conecta a ninguna base de datos.</summary>
internal sealed class RoutesDbContextDesignTimeFactory : IDesignTimeDbContextFactory<RoutesDbContext>
{
    public RoutesDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<RoutesDbContext>()
            .UseNpgsql("Host=localhost;Database=fleetflow", npgsql => npgsql.MigrationsHistoryTable(RoutesModule.MigrationsHistoryTable, RoutesDbContext.Schema))
            .Options;

        return new RoutesDbContext(options, new NoTenant());
    }

    private sealed class NoTenant : ITenantContext
    {
        public Guid? TenantId => null;
    }
}
