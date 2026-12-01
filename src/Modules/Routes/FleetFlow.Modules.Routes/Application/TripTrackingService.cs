using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.Modules.Routes.Domain;
using FleetFlow.Modules.Routes.Infrastructure.Persistence;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FleetFlow.Modules.Routes.Application;

/// <summary>
/// Un paso del simulador GPS (spec 007): mueve cada viaje en curso por las paradas de su ruta y publica su posición.
/// Es un proceso de sistema que recorre todas las empresas, pero nunca desactiva el filtro global:
/// primero obtiene qué empresas tienen viajes en curso y después trabaja con un DbContext fijado a cada una.
/// </summary>
public sealed class TripTrackingService(
    RoutesDbContext db,
    DbContextOptions<RoutesDbContext> dbOptions,
    ITripPositionPublisher publisher,
    IOptions<RouteSimulationOptions> options,
    ILogger<TripTrackingService> logger)
{
    /// <returns>Número de posiciones publicadas.</returns>
    public async Task<int> TickAsync(DateTimeOffset now, CancellationToken ct)
    {
        var tenantIds = await db.Database
            .SqlQuery<Guid>($"SELECT DISTINCT \"TenantId\" AS \"Value\" FROM routes.trips WHERE \"Status\" = {TripStatuses.InProgress}")
            .ToListAsync(ct);

        var published = 0;
        foreach (var tenantId in tenantIds)
        {
            try
            {
                published += await TickTenantAsync(tenantId, now, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Un fallo en una empresa (BD o Redis) no deja sin posiciones a las demás.
                logger.LogWarning(ex, "Fallo al mover los viajes de la empresa {TenantId}", tenantId);
            }
        }

        return published;
    }

    private async Task<int> TickTenantAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct)
    {
        // Fuera de una petición HTTP: el TenantContext del SharedKernel con la empresa fijada a mano.
        var tenantContext = new TenantContext(new HttpContextAccessor());
        tenantContext.UseTenant(tenantId);
        await using var tenantDb = new RoutesDbContext(dbOptions, tenantContext);
        var trips = await tenantDb.Trips.AsNoTracking()
            .Include(t => t.Events)
            .Where(t => t.Status == TripStatuses.InProgress)
            .ToListAsync(ct);
        var routeIds = trips.Select(t => t.RouteId).ToList();
        var routes = await tenantDb.Routes.AsNoTracking()
            .Include(r => r.Stops)
            .Where(r => routeIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, ct);

        var positions = new List<TripPositionDto>();
        var metersPerSecond = options.Value.SpeedKmh / 3.6;
        // Una posición del móvil más reciente que esto manda sobre el simulador (spec 020, CA-12).
        var deviceFreshSince = now.AddSeconds(-options.Value.DeviceTimeoutSeconds);
        foreach (var trip in trips)
        {
            if (!routes.TryGetValue(trip.RouteId, out var route) || route.Stops.Count == 0)
            {
                continue;
            }

            if (IsDeviceFresh(trip.LastPositionSource, trip.LastPositionAt, deviceFreshSince))
            {
                continue;
            }

            var stops = route.Stops.OrderBy(s => s.Order).ToList();
            var meters = Math.Max(0, (now - trip.StartedAt).TotalSeconds) * metersPerSecond;
            var (latitude, longitude, next) = RoutePath.PositionAt(stops.Select(s => (s.Latitude, s.Longitude)).ToList(), meters);
            // Solo si sigue en curso al guardar (un viaje finalizado a la vez no se mueve ni se publica)
            // y si el móvil no ha enviado una posición mientras tanto.
            var updated = await tenantDb.Trips
                .Where(t => t.Id == trip.Id && t.Status == TripStatuses.InProgress)
                .Where(t => !(t.LastPositionSource == PositionSources.Device && t.LastPositionAt > deviceFreshSince))
                .ExecuteUpdateAsync(
                    set => set
                        .SetProperty(t => t.LastLatitude, latitude)
                        .SetProperty(t => t.LastLongitude, longitude)
                        .SetProperty(t => t.LastPositionAt, now)
                        .SetProperty(t => t.LastPositionSource, PositionSources.Simulated),
                    ct);
            if (updated == 0)
            {
                continue;
            }

            positions.Add(new TripPositionDto(
                trip.Id,
                trip.RouteId,
                route.Name,
                trip.VehicleId,
                latitude,
                longitude,
                now,
                trip.PassengersOnBoard(),
                next is { } index ? stops[index].Name : null));
        }

        var published = 0;
        foreach (var position in positions)
        {
            try
            {
                await publisher.PublishAsync(tenantId, position, ct);
                published++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // La posición ya está guardada; se reintenta sola en el siguiente paso.
                logger.LogWarning(ex, "No se pudo publicar la posición del viaje {TripId}", position.TripId);
            }
        }

        return published;
    }

    private static bool IsDeviceFresh(string? source, DateTimeOffset? at, DateTimeOffset freshSince) =>
        source == PositionSources.Device && at > freshSince;
}
