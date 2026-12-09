using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.Modules.Routes.Domain;
using FleetFlow.Modules.Routes.Infrastructure.Persistence;
using FleetFlow.Modules.Tenants.Contracts;
using FleetFlow.SharedKernel.MultiTenancy;

using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Routes.Application;

/// <summary>
/// Enlace de seguimiento para familias (spec 021): la oficina lo genera o revoca y la familia, sin cuenta,
/// consulta el estado del viaje. La página pública nunca desactiva el filtro global: busca la empresa del token
/// y después trabaja con un DbContext fijado a esa empresa (igual que el simulador GPS).
/// </summary>
internal sealed class FamilyTrackingService(
    RoutesDbContext db,
    DbContextOptions<RoutesDbContext> dbOptions,
    ITenantDirectory tenants,
    TrackingTokens tokens,
    IIncidentStatusDirectory incidents,
    TimeProvider timeProvider)
{
    public const string PublicPath = "/seguimiento/";

    /// <summary>Más lejos que esto de la parada del pasajero, la posición del autobús no se envía (privacidad).</summary>
    public const double MaxBusDistanceMeters = 2000;

    /// <summary>Velocidad media para la hora estimada (sin tráfico real).</summary>
    public const double EtaSpeedKmh = 25;

    /// <summary>Una posición más vieja que esto no vale: sin hora estimada ni autobús ("Sin señal del autobús").</summary>
    public static readonly TimeSpan MaxPositionAge = TimeSpan.FromMinutes(2);

    /// <summary>Avisos recientes de la ruta que se miran para el banner (spec 025).</summary>
    private const int MaxNoticesChecked = 20;

    public async Task<ServiceResult<TrackingLinkDto>> GenerateAsync(Guid routeId, Guid passengerId, CancellationToken ct)
    {
        await using var transaction = await db.LockRouteAsync(routeId, ct);
        var passenger = await db.Passengers.AsNoTracking().FirstOrDefaultAsync(p => p.Id == passengerId && p.RouteId == routeId, ct);
        if (passenger is null)
        {
            return ServiceResult<TrackingLinkDto>.NotFound();
        }

        var now = timeProvider.GetUtcNow();
        await RevokeActiveAsync(passengerId, now, ct);
        var (link, token) = tokens.Create(passenger.TenantId, passenger.Id, now);
        db.TrackingLinks.Add(link);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ServiceResult<TrackingLinkDto>.Ok(new TrackingLinkDto(PublicPath + token, link.ExpiresOn));
    }

    public async Task<ServiceResult<TrackingLinkDto>> RevokeAsync(Guid routeId, Guid passengerId, CancellationToken ct)
    {
        await using var transaction = await db.LockRouteAsync(routeId, ct);
        if (!await db.Passengers.AnyAsync(p => p.Id == passengerId && p.RouteId == routeId, ct))
        {
            return ServiceResult<TrackingLinkDto>.NotFound();
        }

        await RevokeActiveAsync(passengerId, timeProvider.GetUtcNow(), ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ServiceResult<TrackingLinkDto>.Ok(new TrackingLinkDto(string.Empty));
    }

    /// <summary>
    /// Estado para la familia. <see cref="PublicTrackingResult.NotFound"/> si el token no existe, está revocado o su pasajero
    /// o ruta ya no están (404); <see cref="PublicTrackingResult.Expired"/> si el enlace era de un curso que ya acabó (410, spec 028).
    /// </summary>
    public async Task<PublicTrackingResult> GetPublicAsync(string token, CancellationToken ct)
    {
        if (!PassengerTrackingLink.IsWellFormed(token))
        {
            return PublicTrackingResult.NotFound;
        }

        var hash = PassengerTrackingLink.Hash(token);
        var tenantId = await db.Database
            .SqlQuery<Guid>($"SELECT \"TenantId\" AS \"Value\" FROM routes.passenger_tracking_links WHERE \"TokenHash\" = {hash} AND \"RevokedAt\" IS NULL")
            .FirstOrDefaultAsync(ct);
        if (tenantId == Guid.Empty)
        {
            return PublicTrackingResult.NotFound;
        }

        // Sin el HttpContext de la petición: si el navegador manda el JWT de otra empresa, no debe mezclarse con la del enlace.
        await using var tenantDb = TenantRoutesDbContext.Create(dbOptions, tenantId);

        var link = await tenantDb.TrackingLinks.AsNoTracking().FirstOrDefaultAsync(l => l.TokenHash == hash && l.RevokedAt == null, ct);
        var passenger = link is null ? null : await tenantDb.Passengers.AsNoTracking().FirstOrDefaultAsync(p => p.Id == link.PassengerId, ct);
        var route = passenger is null ? null
            : await tenantDb.Routes.AsNoTracking().Include(r => r.Stops).FirstOrDefaultAsync(r => r.Id == passenger.RouteId, ct);
        if (passenger is null || route is null)
        {
            return PublicTrackingResult.NotFound;
        }

        // Después de ver que el pasajero y su ruta siguen: si no, es un 404, no un enlace del curso pasado (spec 028).
        var now = timeProvider.GetUtcNow();
        if (link!.IsExpired(now))
        {
            return PublicTrackingResult.Expired;
        }

        var trip = await FindTripAsync(tenantDb, route.Id, now, ct);
        var events = trip?.Events.Where(e => e.PassengerId == passenger.Id).ToList() ?? [];
        var passengerStatus = trip?.StateOf(passenger.Id) ?? PassengerTripStates.Pending;
        var stops = route.Stops.OrderBy(s => s.Order).ToList();
        var stop = stops.FirstOrDefault(s => s.Id == passenger.StopId);

        int? eta = null;
        PublicBusPositionDto? bus = null;
        DateTimeOffset? lastUpdateAt = null;
        var signalLost = false;
        if (trip is { IsInProgress: true })
        {
            lastUpdateAt = trip.LastPositionAt;
            signalLost = trip.LastPositionAt is not { } last || now - last > MaxPositionAge;
            if (stop is not null
                && trip is { LastLatitude: { } latitude, LastLongitude: { } longitude, LastPositionAt: { } at }
                && now - at <= MaxPositionAge)
            {
                var position = (latitude, longitude);
                if (RoutePath.Distance(position, (stop.Latitude, stop.Longitude)) <= MaxBusDistanceMeters)
                {
                    bus = new PublicBusPositionDto(latitude, longitude, at);
                }

                if (passengerStatus == PassengerTripStates.Pending)
                {
                    eta = EtaMinutes(stops, stops.IndexOf(stop), position);
                }
            }
        }

        var notice = await LatestActiveNoticeAsync(tenantDb, tenantId, route.Id, ct);

        var tripStatus = trip is null ? PublicTripStatuses.NoTrip
            : trip.IsInProgress ? PublicTripStatuses.InProgress
            : PublicTripStatuses.Finished;

        return new PublicTrackingResult(new PublicTrackingDto(
            passenger.FirstName,
            route.Name,
            stop?.Name ?? string.Empty,
            tripStatus,
            passengerStatus,
            eta,
            bus,
            lastUpdateAt,
            await tenants.GetNameAsync(tenantId, ct) ?? string.Empty,
            events.FirstOrDefault(e => e.Kind == PassengerTripStates.Boarded)?.At,
            events.FirstOrDefault(e => e.Kind == PassengerTripStates.Alighted)?.At,
            signalLost,
            notice));
    }

    /// <summary>
    /// Spec 025: último aviso de retraso de la ruta cuya incidencia sigue abierta o en curso. Se miran los últimos
    /// avisos y se pregunta a Incidents su estado actual.
    /// </summary>
    private async Task<PublicNoticeDto?> LatestActiveNoticeAsync(RoutesDbContext tenantDb, Guid tenantId, Guid routeId, CancellationToken ct)
    {
        var recent = await tenantDb.FamilyNotices.AsNoTracking()
            .Where(n => n.RouteId == routeId)
            .OrderByDescending(n => n.At)
            .Take(MaxNoticesChecked)
            .ToListAsync(ct);
        if (recent.Count == 0)
        {
            return null;
        }

        var active = await incidents.ActiveAmongAsync(tenantId, recent.Select(n => n.IncidentId).Distinct().ToList(), ct);
        return recent.Where(n => active.Contains(n.IncidentId)).Select(n => new PublicNoticeDto(n.Message, n.DelayMinutes, n.At)).FirstOrDefault();
    }

    /// <summary>
    /// Minutos hasta la parada del pasajero: en línea recta desde el autobús a la siguiente parada y de parada en parada,
    /// a <see cref="EtaSpeedKmh"/>, redondeado hacia arriba. Null si el autobús ya ha pasado su parada.
    /// </summary>
    internal static int? EtaMinutes(IReadOnlyList<Stop> stops, int stopIndex, (double Latitude, double Longitude) bus)
    {
        var points = stops.Select(s => (s.Latitude, s.Longitude)).ToList();
        if (RoutePath.NextStopIndex(points, bus) is not { } next)
        {
            return null;
        }

        // NextStopIndex nunca devuelve la primera parada: si el autobús está más lejos de la segunda
        // que la propia primera, todavía no ha llegado a la primera.
        if (next == 1 && RoutePath.Distance(bus, points[1]) > RoutePath.Distance(points[0], points[1]))
        {
            next = 0;
        }

        if (next > stopIndex)
        {
            return null;
        }

        var meters = RoutePath.Distance(bus, points[next]);
        for (var i = next + 1; i <= stopIndex; i++)
        {
            meters += RoutePath.Distance(points[i - 1], points[i]);
        }

        return (int)Math.Ceiling(meters / (EtaSpeedKmh * 1000 / 60));
    }

    /// <summary>El viaje en curso de la ruta o, si no hay, el último que terminó hoy (hora de Madrid).</summary>
    private static async Task<Trip?> FindTripAsync(RoutesDbContext tenantDb, Guid routeId, DateTimeOffset now, CancellationToken ct)
    {
        var current = await tenantDb.Trips.AsNoTracking().Include(t => t.Events)
            .FirstOrDefaultAsync(t => t.RouteId == routeId && t.Status == TripStatuses.InProgress, ct);
        if (current is not null)
        {
            return current;
        }

        var startOfDay = MadridClock.StartOfDay(now);
        return await tenantDb.Trips.AsNoTracking().Include(t => t.Events)
            .Where(t => t.RouteId == routeId && t.FinishedAt != null && t.FinishedAt >= startOfDay)
            .OrderByDescending(t => t.FinishedAt)
            .FirstOrDefaultAsync(ct);
    }

    private async Task RevokeActiveAsync(Guid passengerId, DateTimeOffset now, CancellationToken ct)
    {
        var active = await db.TrackingLinks.Where(l => l.PassengerId == passengerId && l.RevokedAt == null).ToListAsync(ct);
        active.ForEach(l => l.Revoke(now));
        if (active.Count > 0)
        {
            // Antes de insertar el nuevo: el índice único parcial solo admite un enlace activo por pasajero.
            await db.SaveChangesAsync(ct);
        }
    }
}

/// <summary>Resultado de la página pública: el estado, o por qué no lo hay (404 o, si el curso del enlace ya acabó, 410).</summary>
internal sealed record PublicTrackingResult(PublicTrackingDto? State, bool IsExpired = false)
{
    public static readonly PublicTrackingResult NotFound = new(State: null);

    public static readonly PublicTrackingResult Expired = new(State: null, IsExpired: true);
}

/// <summary>Acceso a un HttpContext que nunca existe: para un <see cref="TenantContext"/> fijado a mano, ajeno al JWT de la petición.</summary>
internal sealed class DetachedHttpContextAccessor : IHttpContextAccessor
{
    public HttpContext? HttpContext
    {
        get => null;
        set { }
    }
}

/// <summary>Hora de Madrid para "hoy" (las rutas son de empresas españolas).</summary>
internal static class MadridClock
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

    public static DateTimeOffset StartOfDay(DateTimeOffset now)
    {
        var local = TimeZoneInfo.ConvertTime(now, Zone);
        var midnight = new DateTime(local.Year, local.Month, local.Day, 0, 0, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(midnight, Zone.GetUtcOffset(midnight)).ToUniversalTime();
    }
}