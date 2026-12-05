using FleetFlow.Modules.Routes.Contracts.Passengers;
using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Domain;

namespace FleetFlow.Modules.Routes.Application;

/// <summary>Mapeo manual dominio → DTO (sin AutoMapper).</summary>
internal static class RouteMappings
{
    public static RouteDto ToDto(this Route route, bool accessibilityWarning = false) => new(
        route.Id,
        route.Name,
        route.VehicleId,
        route.DriverId,
        route.Stops.OrderBy(s => s.Order).Select(ToDto).ToList(),
        route.Version,
        accessibilityWarning);

    public static StopDto ToDto(this Stop stop) =>
        new(stop.Id, stop.Order, stop.Name, stop.Latitude, stop.Longitude, stop.ScheduledTime);

    public static PassengerDto ToDto(this Passenger passenger, Route route, bool hasTrackingLink = false)
    {
        // Las paradas con pasajeros no se pueden quitar; si aun así faltara, se devuelve sin orden ni nombre en vez de fallar.
        var stop = route.Stops.FirstOrDefault(s => s.Id == passenger.StopId);
        return new PassengerDto(passenger.Id, passenger.RouteId, passenger.FullName, passenger.StopId, stop?.Order ?? 0, stop?.Name ?? string.Empty,
            passenger.FamilyEmail, passenger.NotifyBoarding, hasTrackingLink, passenger.NeedsWheelchairSpace);
    }

    public static IReadOnlyList<StopData> ToStopData(this SaveRouteRequest request) =>
        request.Stops!.Select(s => new StopData(s.Name!, s.Latitude!.Value, s.Longitude!.Value, s.ScheduledTime, s.Id)).ToList();
}
