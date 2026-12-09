using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.Modules.Routes.Domain;
using FleetFlow.Modules.Routes.Infrastructure.Persistence;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace FleetFlow.Modules.Routes.Application;

/// <summary>
/// Casos de uso de rutas (handlers propios, sin MediatR).
/// El filtro global del <see cref="RoutesDbContext"/> ya limita las consultas a la empresa actual y oculta las bajas.
/// </summary>
internal sealed class RouteService(
    RoutesDbContext db,
    ITenantContext tenantContext,
    TimeProvider timeProvider,
    IVehicleDirectory vehicleDirectory)
{
    public async Task<IReadOnlyList<RouteSummaryDto>> ListAsync(CancellationToken ct)
    {
        var routes = await db.Routes
            .AsNoTracking()
            .OrderBy(r => r.NormalizedName)
            .ThenBy(r => r.Name)
            .Select(r => new RouteSummaryDto(r.Id, r.Name, r.Stops.Count, r.VehicleId, r.DriverId, false))
            .ToListAsync(ct);

        var warnings = await AccessibilityWarningsAsync(routes.Select(r => (r.Id, r.VehicleId)).ToList(), ct);
        return routes.Select(r => r with { AccessibilityWarning = warnings.Contains(r.Id) }).ToList();
    }

    public async Task<RouteResult> GetAsync(Guid id, CancellationToken ct)
    {
        var route = await db.Routes.AsNoTracking().Include(r => r.Stops).FirstOrDefaultAsync(r => r.Id == id, ct);
        return route is null ? RouteResult.NotFound : RouteResult.Ok(await ToDtoAsync(route, ct));
    }

    public async Task<RouteResult> CreateAsync(SaveRouteRequest request, CancellationToken ct)
    {
        var errors = RouteValidator.Validate(request);
        if (errors.Count > 0)
        {
            return RouteResult.Invalid(errors);
        }

        var tenantId = tenantContext.TenantId
            ?? throw new InvalidOperationException("No hay empresa en el contexto: el endpoint debe exigir el claim tenant_id.");

        var route = Route.Create(tenantId, request.Name!, request.ToStopData());
        if (await NameInUseAsync(route.NormalizedName, exceptId: null, ct))
        {
            return RouteResult.DuplicateName;
        }

        db.Routes.Add(route);
        return await SaveAsync(route, ct);
    }

    public async Task<RouteResult> UpdateAsync(Guid id, SaveRouteRequest request, CancellationToken ct)
    {
        // Con la ruta bloqueada nadie da de alta un pasajero en una parada que se está quitando.
        await using var transaction = await db.LockRouteAsync(id, ct);
        var route = await FindAsync(id, ct);
        if (route is null)
        {
            return RouteResult.NotFound;
        }

        var errors = RouteValidator.Validate(request);
        if (errors.Count > 0)
        {
            return RouteResult.Invalid(errors);
        }

        var keptStopIds = request.Stops!.Where(s => s.Id is not null).Select(s => s.Id!.Value).ToHashSet();
        var removedStopIds = route.Stops.Select(s => s.Id).Where(id => !keptStopIds.Contains(id)).ToList();
        if (removedStopIds.Count > 0 && await db.Passengers.AnyAsync(p => removedStopIds.Contains(p.StopId), ct))
        {
            return RouteResult.StopInUse;
        }

        var before = route.Stops.ToList();
        route.Update(request.Name!, request.ToStopData());
        if (await NameInUseAsync(route.NormalizedName, exceptId: route.Id, ct))
        {
            return RouteResult.DuplicateName;
        }

        // Las paradas nuevas llevan Id generado en el dominio: se marcan como Added explícitamente.
        foreach (var stop in route.Stops.Except(before))
        {
            db.Entry(stop).State = EntityState.Added;
        }

        ExpectVersion(route, request.Version);

        return await CommitAsync(transaction, await SaveAsync(route, ct), ct);
    }

    public async Task<RouteResult> AssignAsync(Guid id, AssignRouteRequest request, CancellationToken ct)
    {
        // Con la ruta bloqueada nadie apunta a otro pasajero en silla entre la comprobación y el guardado (spec 026).
        await using var transaction = await db.LockRouteAsync(id, ct);
        var route = await FindAsync(id, ct);
        if (route is null)
        {
            return RouteResult.NotFound;
        }

        var errors = new Dictionary<string, string[]>();
        if (request.VehicleId == Guid.Empty)
        {
            errors["VehicleId"] = ["El vehículo no puede ser un Id vacío."];
        }

        if (request.DriverId == Guid.Empty)
        {
            errors["DriverId"] = ["El conductor no puede ser un Id vacío."];
        }

        if (errors.Count > 0)
        {
            return RouteResult.Invalid(errors);
        }

        // Una versión atrasada es un conflicto de edición, no de plazas: se responde eso primero.
        if (request.Version is { } clientVersion && clientVersion != route.Version)
        {
            return RouteResult.ConcurrentUpdate;
        }

        // Specs 026 y 028: solo se comprueba al cambiar de vehículo; con el mismo, cambiar el conductor no se bloquea.
        if (request.VehicleId is { } vehicleId && vehicleId != route.VehicleId)
        {
            if (await ExpiredDocuments.BlockReasonAsync(vehicleDirectory, vehicleId, assigning: true, ct) is { } reason)
            {
                return RouteResult.ExpiredDocuments(reason);
            }

            var needed = await db.Passengers.CountAsync(p => p.RouteId == id && p.NeedsWheelchairSpace, ct);
            if (needed > 0)
            {
                var spaces = await vehicleDirectory.GetWheelchairSpacesAsync(new[] { vehicleId }, ct);
                var available = spaces.GetValueOrDefault(vehicleId);
                if (available < needed)
                {
                    return RouteResult.NotEnoughWheelchairSpaces(available, needed);
                }
            }
        }

        route.Assign(request.VehicleId, request.DriverId);
        ExpectVersion(route, request.Version);
        return await CommitAsync(transaction, await SaveAsync(route, ct), ct);
    }

    public async Task<RouteResult> DeleteAsync(Guid id, CancellationToken ct)
    {
        await using var transaction = await db.LockRouteAsync(id, ct);
        var route = await FindAsync(id, ct);
        if (route is null)
        {
            return RouteResult.NotFound;
        }

        if (await db.Trips.AnyAsync(t => t.RouteId == id && t.Status == TripStatuses.InProgress, ct))
        {
            return RouteResult.TripInProgress;
        }

        route.Delete(timeProvider.GetUtcNow());
        return await CommitAsync(transaction, await SaveAsync(route, ct), ct);
    }

    private static async Task<RouteResult> CommitAsync(IDbContextTransaction transaction, RouteResult result, CancellationToken ct)
    {
        if (result.Failure == RouteFailure.None)
        {
            await transaction.CommitAsync(ct);
        }

        return result;
    }

    /// <summary>
    /// Concurrencia optimista: la fila de la ruta siempre se actualiza (aunque solo cambien paradas o asignación)
    /// y se compara con la versión que vio el cliente, si la envía. Si no coincide, SaveChanges lanza
    /// DbUpdateConcurrencyException y se responde 409.
    /// </summary>
    private void ExpectVersion(Route route, uint? clientVersion)
    {
        var entry = db.Entry(route);
        entry.Property(r => r.Name).IsModified = true;
        if (clientVersion is { } version)
        {
            entry.Property(r => r.Version).OriginalValue = version;
        }
    }

    /// <summary>
    /// Rutas (de las dadas) cuyo vehículo asignado tiene menos plazas de silla que pasajeros que las necesitan (spec 026).
    /// Se calcula al leer: así el aviso desaparece en cuanto cambian el vehículo, sus plazas o los pasajeros.
    /// Un vehículo que ya no existe cuenta como 0 plazas. Sin vehículo asignado no hay aviso.
    /// </summary>
    private async Task<HashSet<Guid>> AccessibilityWarningsAsync(IReadOnlyList<(Guid RouteId, Guid? VehicleId)> routes, CancellationToken ct)
    {
        var assigned = routes.Where(r => r.VehicleId is not null).ToList();
        if (assigned.Count == 0)
        {
            return [];
        }

        var routeIds = assigned.Select(r => r.RouteId).ToList();
        var needed = await db.Passengers.AsNoTracking()
            .Where(p => p.NeedsWheelchairSpace && routeIds.Contains(p.RouteId))
            .GroupBy(p => p.RouteId)
            .Select(g => new { RouteId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RouteId, x => x.Count, ct);
        if (needed.Count == 0)
        {
            return [];
        }

        var vehicleIds = assigned.Where(r => needed.ContainsKey(r.RouteId)).Select(r => r.VehicleId!.Value).Distinct().ToList();
        var spaces = await vehicleDirectory.GetWheelchairSpacesAsync(vehicleIds, ct);
        return assigned
            .Where(r => needed.TryGetValue(r.RouteId, out var count) && count > spaces.GetValueOrDefault(r.VehicleId!.Value))
            .Select(r => r.RouteId)
            .ToHashSet();
    }

    private async Task<RouteDto> ToDtoAsync(Route route, CancellationToken ct)
    {
        var warnings = await AccessibilityWarningsAsync(new[] { (route.Id, route.VehicleId) }, ct);
        return route.ToDto(warnings.Contains(route.Id));
    }

    private Task<Route?> FindAsync(Guid id, CancellationToken ct) =>
        db.Routes.Include(r => r.Stops).FirstOrDefaultAsync(r => r.Id == id, ct);

    private Task<bool> NameInUseAsync(string normalizedName, Guid? exceptId, CancellationToken ct) =>
        db.Routes.AnyAsync(r => r.NormalizedName == normalizedName && r.Id != exceptId, ct);

    /// <summary>Guarda y traduce a 409 la violación del índice único (mismo nombre a la vez) y la edición simultánea (xmin).</summary>
    private async Task<RouteResult> SaveAsync(Route route, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return RouteResult.Ok(await ToDtoAsync(route, ct));
        }
        catch (DbUpdateConcurrencyException)
        {
            return RouteResult.ConcurrentUpdate;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return RouteResult.DuplicateName;
        }
    }
}
