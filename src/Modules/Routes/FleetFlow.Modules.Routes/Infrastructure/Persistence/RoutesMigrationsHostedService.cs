using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FleetFlow.Modules.Routes.Infrastructure.Persistence;

/// <summary>
/// Aplica las migraciones del esquema <c>routes</c> al arrancar la API.
/// Cuando IModule tenga InitializeAsync (rama de Tenants), esto pasará a RoutesModule.InitializeAsync.
/// </summary>
internal sealed class RoutesMigrationsHostedService(IServiceScopeFactory scopeFactory) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RoutesDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
