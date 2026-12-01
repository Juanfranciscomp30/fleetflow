using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.Modules.Routes.Domain;
using FleetFlow.Modules.Routes.Infrastructure;
using FleetFlow.Modules.Routes.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetFlow.Modules.Routes.Application;

/// <summary>
/// Posición real del GPS del móvil del conductor (spec 020, CA-10). Solo el conductor asignado a la ruta del viaje en curso;
/// para cualquier otro, el viaje no existe (404). Las lecturas imprecisas o desordenadas se descartan sin error.
/// </summary>
internal sealed class DevicePositionService(
    RoutesDbContext db,
    CurrentUser currentUser,
    ITripPositionPublisher publisher,
    TimeProvider timeProvider,
    ILogger<DevicePositionService> logger)
{
    /// <summary>Precisión peor que esta (en metros) no se usa: el GPS aún no tiene buena señal.</summary>
    public const double MaxAccuracyMeters = 100;

    /// <summary>Margen para el reloj del móvil: con más diferencia (adelantado o atrasado), se usa la hora del servidor.</summary>
    private static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(1);

    /// <returns>Null si el viaje no existe para este conductor; si no, los errores de validación (vacío si todo va bien).</returns>
    public async Task<Dictionary<string, string[]>?> ReportAsync(Guid tripId, DevicePositionRequest request, CancellationToken ct)
    {
        var trip = await db.Trips.AsNoTracking()
            .Include(t => t.Events)
            .FirstOrDefaultAsync(t => t.Id == tripId && t.Status == TripStatuses.InProgress, ct);
        if (trip is null)
        {
            return null;
        }

        var route = await db.Routes.AsNoTracking().Include(r => r.Stops).FirstOrDefaultAsync(r => r.Id == trip.RouteId, ct);
        if (route is null || currentUser.UserId is not { } userId || route.DriverId != userId)
        {
            return null;
        }

        // Después de comprobar el viaje: otro conductor u otra empresa reciben 404, no 400.
        var errors = Validate(request);
        if (errors.Count > 0 || request.AccuracyMeters > MaxAccuracyMeters)
        {
            return errors;
        }

        var now = timeProvider.GetUtcNow();
        // Un reloj muy desfasado haría que el simulador la pisara al instante (atrasado) o se apartara de más (adelantado).
        var at = (request.At - now).Duration() > MaxClockSkew ? now : request.At;
        // Guarda solo si sigue en curso y la lectura es más nueva que la última del móvil: las desordenadas no la pisan.
        // Frente a una posición simulada (hora del servidor) siempre gana el móvil, aunque su reloj vaya unos segundos atrás.
        var updated = await db.Trips
            .Where(t => t.Id == tripId && t.Status == TripStatuses.InProgress)
            .Where(t => t.LastPositionSource != PositionSources.Device || t.LastPositionAt == null || t.LastPositionAt < at)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(t => t.LastLatitude, request.Latitude)
                    .SetProperty(t => t.LastLongitude, request.Longitude)
                    .SetProperty(t => t.LastPositionAt, at)
                    .SetProperty(t => t.LastPositionSource, PositionSources.Device),
                ct);
        if (updated == 0)
        {
            return errors;
        }

        var stops = route.Stops.OrderBy(s => s.Order).ToList();
        var next = RoutePath.NextStopIndex(stops.Select(s => (s.Latitude, s.Longitude)).ToList(), (request.Latitude, request.Longitude));
        var position = new TripPositionDto(
            trip.Id,
            trip.RouteId,
            route.Name,
            trip.VehicleId,
            request.Latitude,
            request.Longitude,
            at,
            trip.PassengersOnBoard(),
            next is { } index ? stops[index].Name : null,
            PositionSources.Device);
        try
        {
            await publisher.PublishAsync(trip.TenantId, position, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // La posición ya está guardada: la oficina la verá en la siguiente recarga del mapa.
            logger.LogWarning(ex, "No se pudo publicar la posición del móvil del viaje {TripId}", trip.Id);
        }

        return errors;
    }

    private static Dictionary<string, string[]> Validate(DevicePositionRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (!double.IsFinite(request.Latitude) || request.Latitude is < -90 or > 90)
        {
            errors["Latitude"] = ["La latitud debe estar entre -90 y 90."];
        }

        if (!double.IsFinite(request.Longitude) || request.Longitude is < -180 or > 180)
        {
            errors["Longitude"] = ["La longitud debe estar entre -180 y 180."];
        }

        if (!double.IsFinite(request.AccuracyMeters) || request.AccuracyMeters < 0)
        {
            errors["AccuracyMeters"] = ["La precisión no puede ser negativa."];
        }

        return errors;
    }
}
