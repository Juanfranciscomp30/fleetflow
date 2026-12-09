using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.Modules.Routes.Domain;
using FleetFlow.Modules.Routes.Infrastructure;
using FleetFlow.Modules.Routes.Infrastructure.Persistence;
using FleetFlow.SharedKernel.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace FleetFlow.Modules.Routes.Application;

/// <summary>
/// Casos de uso de viajes (spec 006). El filtro global limita a la empresa actual; además, un conductor
/// solo ve y opera las rutas y viajes que tiene asignados (para él, lo demás no existe: 404).
/// </summary>
internal sealed class TripService(RoutesDbContext db, CurrentUser currentUser, TimeProvider timeProvider, IVehicleDirectory vehicles)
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

    /// <summary>
    /// Inicia el viaje de la ruta. Spec 023: un Driver debe enviar la revisión de salida; si lleva fallos, se publica
    /// <see cref="TripInspectionFailedIntegrationEvent"/> por Outbox en la misma transacción (Incidents abre la avería).
    /// </summary>
    public async Task<ServiceResult<TripDto>> StartAsync(Guid routeId, StartTripRequest? request, CancellationToken ct)
    {
        await using var transaction = await db.LockRouteAsync(routeId, ct);
        var route = await db.Routes.AsNoTracking().Include(r => r.Stops).FirstOrDefaultAsync(r => r.Id == routeId, ct);
        if (route is null || !CanOperate(route.DriverId))
        {
            return ServiceResult<TripDto>.NotFound();
        }

        // Después de comprobar la ruta: otra empresa o un conductor ajeno reciben 404, no 400.
        // La oficina puede iniciar sin revisión (caso excepcional); si la envía, se valida y se guarda igual.
        List<TripInspectionItem>? items = null;
        if (currentUser.IsDriverOnly || request?.Inspection is not null)
        {
            var errors = TripInspectionValidator.Validate(request?.Inspection, out var validItems);
            if (errors.Count > 0)
            {
                return ServiceResult<TripDto>.Invalid(errors);
            }

            items = validItems;
        }

        if (await db.Trips.AnyAsync(t => t.RouteId == routeId && t.Status == TripStatuses.InProgress, ct))
        {
            return ServiceResult<TripDto>.Conflict(AlreadyInProgress);
        }

        // Spec 028: un autocar con un documento caducado no sale (lo pide igual el conductor que la oficina).
        if (await ExpiredDocuments.BlockReasonAsync(vehicles, route.VehicleId, assigning: false, ct) is { } reason)
        {
            return ServiceResult<TripDto>.Conflict(reason, ExpiredDocuments.Title);
        }

        var now = timeProvider.GetUtcNow();
        var passengers = await db.Passengers.AsNoTracking().Where(p => p.RouteId == routeId).ToListAsync(ct);
        var trip = Trip.Start(route, passengers, now);
        db.Trips.Add(trip);

        TripInspection? inspection = null;
        if (items is not null)
        {
            var submittedBy = currentUser.UserId
                ?? throw new InvalidOperationException("La revisión de salida necesita el usuario (claim sub).");
            inspection = TripInspection.Submit(trip, submittedBy, items, now);
            db.TripInspections.Add(inspection);
            if (inspection.HasFailures)
            {
                db.OutboxMessages.Add(OutboxMessage.From(new TripInspectionFailedIntegrationEvent(
                    Guid.CreateVersion7(now),
                    now,
                    trip.TenantId,
                    trip.Id,
                    trip.VehicleId,
                    trip.RouteId,
                    submittedBy,
                    inspection.Items
                        .Where(i => !i.Ok)
                        .Select(i => new FailedInspectionItem(i.Key, InspectionItems.LabelOf(i.Key), i.Note ?? string.Empty))
                        .ToList())));
            }
        }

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

        return ServiceResult<TripDto>.Ok(ToDto(trip, route, inspection));
    }

    /// <summary>Revisión de salida del viaje (spec 023). 404 si el viaje no es visible para el usuario o no tiene revisión.</summary>
    public async Task<ServiceResult<TripInspectionDto>> InspectionAsync(Guid tripId, CancellationToken ct)
    {
        var trip = await FindAsync(tripId, ct);
        if (trip is null)
        {
            return ServiceResult<TripInspectionDto>.NotFound();
        }

        var inspection = await db.TripInspections.AsNoTracking().FirstOrDefaultAsync(i => i.TripId == tripId, ct);
        return inspection is null
            ? ServiceResult<TripInspectionDto>.NotFound()
            : ServiceResult<TripInspectionDto>.Ok(new TripInspectionDto(
                inspection.TripId,
                inspection.DriverId,
                inspection.VehicleId,
                inspection.SubmittedAt,
                inspection.HasFailures,
                inspection.Items.Select(i => new InspectionItemDto(i.Key, InspectionItems.LabelOf(i.Key), i.Ok, i.Note)).ToList()));
    }

    /// <summary>Viaje en curso de la ruta (spec 015). 404 si no hay o si la ruta no es del conductor.</summary>
    public async Task<ServiceResult<TripDto>> CurrentAsync(Guid routeId, CancellationToken ct)
    {
        var route = await db.Routes.AsNoTracking().FirstOrDefaultAsync(r => r.Id == routeId, ct);
        if (route is null || !CanOperate(route.DriverId))
        {
            return ServiceResult<TripDto>.NotFound();
        }

        var trip = await db.Trips.AsNoTracking()
            .Include(t => t.Events)
            .FirstOrDefaultAsync(t => t.RouteId == routeId && t.Status == TripStatuses.InProgress, ct);
        return trip is null ? ServiceResult<TripDto>.NotFound() : ServiceResult<TripDto>.Ok(ToDto(trip, route, await InspectionOfAsync(trip.Id, ct)));
    }

    public async Task<ServiceResult<TripDto>> GetAsync(Guid tripId, CancellationToken ct)
    {
        var trip = await FindAsync(tripId, ct);
        return trip is null ? ServiceResult<TripDto>.NotFound() : ServiceResult<TripDto>.Ok(await ToDtoAsync(trip, ct));
    }

    public async Task<ServiceResult<TripDto>> RecordAsync(Guid tripId, RecordBoardingRequest request, CancellationToken ct)
    {
        await using var transaction = await LockTripRouteAsync(tripId, ct);
        var trip = await FindAsync(tripId, ct);
        if (trip is null)
        {
            return ServiceResult<TripDto>.NotFound();
        }

        // Después de comprobar el viaje: otra empresa o un conductor ajeno reciben 404, no 400.
        if (request.Kind is not (PassengerTripStates.Boarded or PassengerTripStates.Alighted))
        {
            return ServiceResult<TripDto>.Invalid("Kind", "El tipo debe ser Boarded o Alighted.");
        }

        if (!trip.HasPassenger(request.PassengerId))
        {
            return ServiceResult<TripDto>.NotFound();
        }

        var before = trip.Events.Count;
        if (trip.Record(request.PassengerId, request.Kind, timeProvider.GetUtcNow()) is { } conflict)
        {
            return ServiceResult<TripDto>.Conflict(conflict);
        }

        var passenger = await db.Passengers.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.PassengerId, ct);
        foreach (var added in trip.Events.Skip(before))
        {
            db.Entry(added).State = EntityState.Added;

            // Spec 021: aviso a la familia por Outbox, en la misma transacción que la subida o bajada.
            db.OutboxMessages.Add(OutboxMessage.From(new PassengerBoardingChangedIntegrationEvent(
                Guid.CreateVersion7(),
                added.At,
                trip.TenantId,
                added.PassengerId,
                trip.Id,
                added.Kind,
                added.At,
                passenger?.FirstName ?? string.Empty,
                passenger?.FamilyEmail,
                passenger?.NotifyBoarding ?? false)));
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
            .Select(t => new ActiveTripDto(
                t.Id,
                t.RouteId,
                names.GetValueOrDefault(t.RouteId, string.Empty),
                t.VehicleId,
                t.DriverId,
                t.StartedAt,
                t.PassengersOnBoard(),
                t.LastLatitude,
                t.LastLongitude,
                t.LastPositionAt,
                t.LastPositionSource))
            .ToList();
    }

    /// <summary>Un conductor solo opera los viajes de las rutas que tiene asignadas ahora (si se reasigna, pasa al nuevo).</summary>
    private bool CanOperate(Guid? routeDriverId) =>
        !currentUser.IsDriverOnly || (currentUser.UserId is { } userId && routeDriverId == userId);

    private async Task<Trip?> FindAsync(Guid tripId, CancellationToken ct)
    {
        var trip = await db.Trips.Include(t => t.Events).FirstOrDefaultAsync(t => t.Id == tripId, ct);
        if (trip is null)
        {
            return null;
        }

        var routeDriverId = await db.Routes.Where(r => r.Id == trip.RouteId).Select(r => r.DriverId).FirstOrDefaultAsync(ct);
        return CanOperate(routeDriverId) ? trip : null;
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
        return ToDto(trip, route, await InspectionOfAsync(trip.Id, ct));
    }

    private Task<TripInspection?> InspectionOfAsync(Guid tripId, CancellationToken ct) =>
        db.TripInspections.AsNoTracking().FirstOrDefaultAsync(i => i.TripId == tripId, ct);

    /// <summary>Pasajeros del viaje con su estado. <paramref name="route"/> es null si la ruta se dio de baja.</summary>
    private static TripDto ToDto(Trip trip, Route? route, TripInspection? inspection)
    {
        var tripPassengers = trip.Passengers
            .Select(p => new TripPassengerDto(p.PassengerId, p.FullName, p.StopId, p.StopOrder, trip.StateOf(p.PassengerId)))
            .OrderBy(p => p.StopOrder)
            .ThenBy(p => p.FullName, StringComparer.CurrentCulture)
            .ToList();

        return new TripDto(trip.Id, trip.RouteId, route?.Name ?? string.Empty, trip.VehicleId, trip.DriverId, trip.Status, trip.StartedAt, trip.FinishedAt, tripPassengers, InspectionStatusOf(inspection),
            trip.LastLatitude, trip.LastLongitude, trip.LastPositionAt, trip.LastPositionSource);
    }

    /// <summary>"Sin revisión" (None) si la oficina inició el viaje sin ella (spec 023, CA-5).</summary>
    private static string InspectionStatusOf(TripInspection? inspection) => inspection switch
    {
        null => TripInspectionStates.None,
        { HasFailures: true } => TripInspectionStates.WithFailures,
        _ => TripInspectionStates.Ok,
    };
}
