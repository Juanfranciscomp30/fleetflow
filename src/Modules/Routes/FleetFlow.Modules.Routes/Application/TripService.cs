using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.Modules.Routes.Domain;
using FleetFlow.Modules.Routes.Infrastructure;
using FleetFlow.Modules.Routes.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace FleetFlow.Modules.Routes.Application;

/// <summary>
/// Casos de uso de viajes (spec 006). El filtro global limita a la empresa actual; además, un conductor
/// solo ve y opera las rutas y viajes que tiene asignados (para él, lo demás no existe: 404).
/// </summary>
internal sealed class TripService(RoutesDbContext db, CurrentUser currentUser, TimeProvider timeProvider)
{
    private const string AlreadyInProgress = "La ruta ya tiene un viaje en curso.";

    public async Task<IReadOnlyList<RouteDto>> MyRoutesAsync(CancellationToken ct)
    {
        var userId = currentUser.UserId;
        var routes = await db.Routes.AsNoTracking()
            .Include(r => r.Stops)
            .Where(r => r.DriverId != null && r.DriverId == userId)
            .OrderBy(r => r.Name)
            .ToListAsync(ct);
        return routes.Select(r => r.ToDto()).ToList();
    }

    public async Task<ServiceResult<TripDto>> StartAsync(Guid routeId, CancellationToken ct)
    {
        await using var transaction = await db.LockRouteAsync(routeId, ct);
        var route = await db.Routes.AsNoTracking().Include(r => r.Stops).FirstOrDefaultAsync(r => r.Id == routeId, ct);
        if (route is null || !CanOperate(route.DriverId, null))
        {
            return ServiceResult<TripDto>.NotFound();
        }

        if (await db.Trips.AnyAsync(t => t.RouteId == routeId && t.Status == TripStatuses.InProgress, ct))
        {
            return ServiceResult<TripDto>.Conflict(AlreadyInProgress);
        }

        var trip = Trip.Start(route, timeProvider.GetUtcNow());
        db.Trips.Add(trip);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Dos inicios simultáneos: el índice único parcial garantiza un solo viaje en curso por ruta.
            return ServiceResult<TripDto>.Conflict(AlreadyInProgress);
        }

        return ServiceResult<TripDto>.Ok(await ToDtoAsync(trip, route, ct));
    }

    public async Task<ServiceResult<TripDto>> GetAsync(Guid tripId, CancellationToken ct)
    {
        var trip = await FindAsync(tripId, ct);
        return trip is null ? ServiceResult<TripDto>.NotFound() : ServiceResult<TripDto>.Ok(await ToDtoAsync(trip, ct));
    }

    public async Task<ServiceResult<TripDto>> RecordAsync(Guid tripId, RecordBoardingRequest request, CancellationToken ct)
    {
        if (request.Kind is not (PassengerTripStates.Boarded or PassengerTripStates.Alighted))
        {
            return ServiceResult<TripDto>.Invalid("Kind", "El tipo debe ser Boarded o Alighted.");
        }

        await using var transaction = await LockTripRouteAsync(tripId, ct);
        var trip = await FindAsync(tripId, ct);
        if (trip is null
            || !await db.Passengers.AnyAsync(p => p.Id == request.PassengerId && p.RouteId == trip.RouteId, ct))
        {
            return ServiceResult<TripDto>.NotFound();
        }

        var before = trip.Events.Count;
        if (trip.Record(request.PassengerId, request.Kind, timeProvider.GetUtcNow()) is { } conflict)
        {
            return ServiceResult<TripDto>.Conflict(conflict);
        }

        foreach (var added in trip.Events.Skip(before))
        {
            db.Entry(added).State = EntityState.Added;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ServiceResult<TripDto>.Ok(await ToDtoAsync(trip, ct));
    }

    public async Task<ServiceResult<TripDto>> FinishAsync(Guid tripId, CancellationToken ct)
    {
        await using var transaction = await LockTripRouteAsync(tripId, ct);
        var trip = await FindAsync(tripId, ct);
        if (trip is null)
        {
            return ServiceResult<TripDto>.NotFound();
        }

        if (trip.Finish(timeProvider.GetUtcNow()) is { } conflict)
        {
            return ServiceResult<TripDto>.Conflict(conflict);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ServiceResult<TripDto>.Ok(await ToDtoAsync(trip, ct));
    }

    public async Task<IReadOnlyList<ActiveTripDto>> ActiveAsync(CancellationToken ct)
    {
        var trips = await db.Trips.AsNoTracking()
            .Include(t => t.Events)
            .Where(t => t.Status == TripStatuses.InProgress)
            .OrderBy(t => t.StartedAt)
            .ToListAsync(ct);
        var routeIds = trips.Select(t => t.RouteId).ToList();
        // Rutas dadas de baja con un viaje aún en curso: salen sin nombre (el filtro global las oculta).
        var names = await db.Routes.AsNoTracking()
            .Where(r => routeIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, r => r.Name, ct);

        return trips
            .Select(t => new ActiveTripDto(t.Id, t.RouteId, names.GetValueOrDefault(t.RouteId, string.Empty), t.VehicleId, t.DriverId, t.StartedAt, t.PassengersOnBoard()))
            .ToList();
    }

    /// <summary>Un conductor opera el viaje si lo inició él o si la ruta está asignada ahora a él (reasignación a mitad de viaje).</summary>
    private bool CanOperate(Guid? routeDriverId, Guid? tripDriverId) =>
        !currentUser.IsDriverOnly
        || (currentUser.UserId is { } userId && (routeDriverId == userId || tripDriverId == userId));

    private async Task<Trip?> FindAsync(Guid tripId, CancellationToken ct)
    {
        var trip = await db.Trips.Include(t => t.Events).FirstOrDefaultAsync(t => t.Id == tripId, ct);
        if (trip is null)
        {
            return null;
        }

        var routeDriverId = await db.Routes.Where(r => r.Id == trip.RouteId).Select(r => r.DriverId).FirstOrDefaultAsync(ct);
        return CanOperate(routeDriverId, trip.DriverId) ? trip : null;
    }

    /// <summary>Bloquea la ruta del viaje (ver <see cref="RoutesDbContext.LockRouteAsync"/>) antes de leer el viaje.</summary>
    private async Task<IDbContextTransaction> LockTripRouteAsync(Guid tripId, CancellationToken ct)
    {
        var routeId = await db.Trips.Where(t => t.Id == tripId).Select(t => t.RouteId).FirstOrDefaultAsync(ct);
        return await db.LockRouteAsync(routeId, ct);
    }

    private async Task<TripDto> ToDtoAsync(Trip trip, CancellationToken ct)
    {
        var route = await db.Routes.AsNoTracking().Include(r => r.Stops).FirstOrDefaultAsync(r => r.Id == trip.RouteId, ct);
        return await ToDtoAsync(trip, route, ct);
    }

    /// <summary>Pasajeros activos de la ruta con su estado en el viaje. <paramref name="route"/> es null si la ruta se dio de baja.</summary>
    private async Task<TripDto> ToDtoAsync(Trip trip, Route? route, CancellationToken ct)
    {
        var passengers = await db.Passengers.AsNoTracking()
            .Where(p => p.RouteId == trip.RouteId)
            .ToListAsync(ct);
        var stops = (route?.Stops ?? []).ToDictionary(s => s.Id);

        var tripPassengers = passengers
            .Select(p => new TripPassengerDto(
                p.Id,
                p.FullName,
                p.StopId,
                stops.TryGetValue(p.StopId, out var stop) ? stop.Order : 0,
                trip.StateOf(p.Id)))
            .OrderBy(p => p.StopOrder)
            .ThenBy(p => p.FullName, StringComparer.CurrentCulture)
            .ToList();

        return new TripDto(trip.Id, trip.RouteId, route?.Name ?? string.Empty, trip.VehicleId, trip.DriverId, trip.Status, trip.StartedAt, trip.FinishedAt, tripPassengers);
    }
}
