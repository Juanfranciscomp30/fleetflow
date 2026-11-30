using FleetFlow.Modules.Routes.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FleetFlow.Modules.Routes.Infrastructure.Tracking;

/// <summary>Lanza un paso del simulador GPS cada <see cref="RouteSimulationOptions.IntervalSeconds"/> segundos.</summary>
internal sealed class TripSimulationHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<RouteSimulationOptions> options,
    TimeProvider timeProvider,
    ILogger<TripSimulationHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, options.Value.IntervalSeconds)), timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var tracking = scope.ServiceProvider.GetRequiredService<TripTrackingService>();
                await tracking.TickAsync(timeProvider.GetUtcNow(), stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Un fallo puntual (BD o Redis caídos) no debe parar el simulador.
                logger.LogWarning(ex, "Fallo en un paso del simulador GPS");
            }
        }
    }
}
