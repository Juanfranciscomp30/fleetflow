using System.Net.Mail;
using FleetFlow.Modules.Routes.Contracts.Passengers;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.Modules.Routes.Domain;
using FleetFlow.Modules.Routes.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Routes.Application;

/// <summary>Casos de uso de pasajeros por parada (spec 006). El filtro global limita a la empresa actual.</summary>
internal sealed class PassengerService(RoutesDbContext db, TimeProvider timeProvider)
{
    public const int MaxNameLength = 100;

    public const int MaxEmailLength = 200;

    public async Task<ServiceResult<IReadOnlyList<PassengerDto>>> ListAsync(Guid routeId, CancellationToken ct)
    {
        var route = await FindRouteAsync(routeId, ct);
        if (route is null)
        {
            return ServiceResult<IReadOnlyList<PassengerDto>>.NotFound();
        }

        var passengers = await db.Passengers.AsNoTracking().Where(p => p.RouteId == routeId).ToListAsync(ct);
        var ids = passengers.Select(p => p.Id).ToList();
        // Spec 028: un enlace del curso pasado ya no cuenta; la oficina tiene que generar el del curso nuevo.
        var now = timeProvider.GetUtcNow();
        var withLink = (await db.TrackingLinks.AsNoTracking()
            .Where(l => ids.Contains(l.PassengerId) && l.RevokedAt == null && l.ExpiresAt > now)
            .Select(l => l.PassengerId)
            .ToListAsync(ct)).ToHashSet();
        return ServiceResult<IReadOnlyList<PassengerDto>>.Ok(passengers
            .Select(p => p.ToDto(route, withLink.Contains(p.Id)))
            .OrderBy(p => p.StopOrder)
            .ThenBy(p => p.FullName, StringComparer.CurrentCulture)
            .ToList());
    }

    public async Task<ServiceResult<PassengerDto>> CreateAsync(Guid routeId, SavePassengerRequest request, CancellationToken ct)
    {
        // Con la ruta bloqueada, la parada no puede desaparecer entre la validación y el guardado.
        await using var transaction = await db.LockRouteAsync(routeId, ct);
        var route = await FindRouteAsync(routeId, ct);
        if (route is null)
        {
            return ServiceResult<PassengerDto>.NotFound();
        }

        if (Validate(route, request) is { } invalid)
        {
            return invalid;
        }

        var passenger = Passenger.Create(route.TenantId, route.Id, request.StopId, request.FullName!, request.NeedsWheelchairSpace ?? false);
        db.Passengers.Add(passenger);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ServiceResult<PassengerDto>.Ok(passenger.ToDto(route));
    }

    public async Task<ServiceResult<PassengerDto>> UpdateAsync(Guid routeId, Guid passengerId, SavePassengerRequest request, CancellationToken ct)
    {
        await using var transaction = await db.LockRouteAsync(routeId, ct);
        var route = await FindRouteAsync(routeId, ct);
        var passenger = await db.Passengers.FirstOrDefaultAsync(p => p.Id == passengerId && p.RouteId == routeId, ct);
        if (route is null || passenger is null)
        {
            return ServiceResult<PassengerDto>.NotFound();
        }

        if (Validate(route, request) is { } invalid)
        {
            return invalid;
        }

        passenger.Update(request.StopId, request.FullName!, request.NeedsWheelchairSpace ?? passenger.NeedsWheelchairSpace);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ServiceResult<PassengerDto>.Ok(passenger.ToDto(route));
    }

    public async Task<ServiceResult<PassengerDto>> DeleteAsync(Guid routeId, Guid passengerId, CancellationToken ct)
    {
        await using var transaction = await db.LockRouteAsync(routeId, ct);
        var route = await FindRouteAsync(routeId, ct);
        var passenger = await db.Passengers.FirstOrDefaultAsync(p => p.Id == passengerId && p.RouteId == routeId, ct);
        if (route is null || passenger is null)
        {
            return ServiceResult<PassengerDto>.NotFound();
        }

        var trip = await db.Trips.AsNoTracking().Include(t => t.Events)
            .FirstOrDefaultAsync(t => t.RouteId == routeId && t.Status == TripStatuses.InProgress, ct);
        if (trip?.StateOf(passengerId) == PassengerTripStates.Boarded)
        {
            return ServiceResult<PassengerDto>.Conflict("El pasajero va a bordo de un viaje en curso: registra antes su bajada.");
        }

        passenger.Delete(timeProvider.GetUtcNow());
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ServiceResult<PassengerDto>.Ok(passenger.ToDto(route));
    }

    /// <summary>Correo de la familia y aviso de subida/bajada (spec 021).</summary>
    public async Task<ServiceResult<PassengerDto>> SetFamilyContactAsync(
        Guid routeId, Guid passengerId, SaveFamilyContactRequest request, CancellationToken ct)
    {
        var route = await FindRouteAsync(routeId, ct);
        var passenger = await db.Passengers.FirstOrDefaultAsync(p => p.Id == passengerId && p.RouteId == routeId, ct);
        if (route is null || passenger is null)
        {
            return ServiceResult<PassengerDto>.NotFound();
        }

        var email = request.Email?.Trim();
        if (!string.IsNullOrEmpty(email) && (email.Length > MaxEmailLength || !MailAddress.TryCreate(email, out var parsed) || parsed.Address != email))
        {
            return ServiceResult<PassengerDto>.Invalid("Email", $"El correo no es válido (máx. {MaxEmailLength}).");
        }

        if (request.NotifyBoarding && string.IsNullOrEmpty(email))
        {
            return ServiceResult<PassengerDto>.Invalid("Email", "Para avisar a la familia hace falta su correo.");
        }

        passenger.SetFamilyContact(email, request.NotifyBoarding);
        await db.SaveChangesAsync(ct);
        return ServiceResult<PassengerDto>.Ok(passenger.ToDto(route));
    }

    private Task<Route?> FindRouteAsync(Guid routeId, CancellationToken ct) =>
        db.Routes.AsNoTracking().Include(r => r.Stops).FirstOrDefaultAsync(r => r.Id == routeId, ct);

    private static ServiceResult<PassengerDto>? Validate(Route route, SavePassengerRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Trim().Length > MaxNameLength)
        {
            return ServiceResult<PassengerDto>.Invalid("FullName", $"El nombre es obligatorio (máx. {MaxNameLength}).");
        }

        return route.Stops.Any(s => s.Id == request.StopId)
            ? null
            : ServiceResult<PassengerDto>.Invalid("StopId", "La parada no pertenece a esta ruta.");
    }
}
