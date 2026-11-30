using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.Modules.Routes.Domain;
using FleetFlow.Modules.Routes.Infrastructure.Persistence;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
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
    IOptions<RouteSimulationOptions> options)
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
            published += await TickTenantAsync(tenantId, now, ct);
        }

        return published;
    }

    private async Task<int> TickTenantAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct)
    {
        // Fuera de una petición HTTP: el TenantContext del SharedKernel con la empresa fijada a mano.
        var tenantContext = new TenantContext(new HttpContextAccessor());
        tenantContext.UseTenant(tenantId);
        await using var tenantDb = new RoutesDbContext(dbOptions, tenantContext);
        var trips = await tenantDb.Trips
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
        foreach (var trip in trips)
        {
            if (!routes.TryGetValue(trip.RouteId, out var route) || route.Stops.Count == 0)
            {
                continue;
            }

            var stops = route.Stops.OrderBy(s => s.Order).ToList();
            var meters = Math.Max(0, (now - trip.StartedAt).TotalSeconds) * metersPerSecond;
            var (latitude, longitude, next) = RoutePath.PositionAt(stops.Select(s => (s.Latitude, s.Longitude)).ToList(), meters);
            trip.MoveTo(latitude, longitude, now);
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

        await tenantDb.SaveChangesAsync(ct);
        foreach (var position in positions)
        {
            await publisher.PublishAsync(tenantId, position, ct);
        }

        return positions.Count;
    }
}
