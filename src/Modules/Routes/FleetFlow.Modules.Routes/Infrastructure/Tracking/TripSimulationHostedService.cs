using FleetFlow.Modules.Routes.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace FleetFlow.Modules.Routes.Infrastructure.Tracking;

/// <summary>
/// Lanza un paso del simulador GPS cada <see cref="RouteSimulationOptions.IntervalSeconds"/> segundos,
/// solo en la instancia que tiene el <see cref="TrackingLeaderLock"/>.
/// </summary>
internal sealed class TripSimulationHostedService(
    IServiceScopeFactory scopeFactory,
    NpgsqlDataSource dataSource,
    IOptions<RouteSimulationOptions> options,
    IHostEnvironment environment,
    TimeProvider timeProvider,
    ILogger<TripSimulationHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Value.Enabled is null && environment.IsEnvironment("Testing"))
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, options.Value.IntervalSeconds)), timeProvider);
        await using var leader = new TrackingLeaderLock(dataSource);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                if (!await leader.TryAcquireAsync(stoppingToken))
                {
                    continue;
                }

                await using var scope = scopeFactory.CreateAsyncScope();
                var tracking = scope.ServiceProvider.GetRequiredService<TripTrackingService>();
                await tracking.TickAsync(timeProvider.GetUtcNow(), stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Un fallo puntual (BD o Redis caídos) no debe parar el simulador.
                logger.LogWarning(ex, "Fallo en un paso del simulador GPS");
                await leader.DisposeAsync(); // Se vuelve a pedir el bloqueo en el siguiente paso (nunca lanza).
            }
        }
    }
}
