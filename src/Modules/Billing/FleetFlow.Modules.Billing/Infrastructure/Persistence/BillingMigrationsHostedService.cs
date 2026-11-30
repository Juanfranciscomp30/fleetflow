using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FleetFlow.Modules.Billing.Infrastructure.Persistence;

/// <summary>
/// Aplica las migraciones del esquema <c>billing</c> al arrancar la API.
/// Cuando IModule tenga InitializeAsync (rama de Tenants), esto pasará a BillingModule.InitializeAsync.
/// </summary>
internal sealed class BillingMigrationsHostedService(IServiceScopeFactory scopeFactory) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
