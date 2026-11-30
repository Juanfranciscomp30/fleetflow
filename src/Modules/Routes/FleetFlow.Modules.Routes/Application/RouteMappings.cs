using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Domain;

namespace FleetFlow.Modules.Routes.Application;

/// <summary>Mapeo manual dominio → DTO (sin AutoMapper).</summary>
internal static class RouteMappings
{
    public static RouteDto ToDto(this Route route) => new(
        route.Id,
        route.Name,
        route.VehicleId,
        route.DriverId,
        route.Stops.OrderBy(s => s.Order).Select(ToDto).ToList(),
        route.Version);

    public static StopDto ToDto(this Stop stop) =>
        new(stop.Id, stop.Order, stop.Name, stop.Latitude, stop.Longitude, stop.ScheduledTime);

    public static IReadOnlyList<StopData> ToStopData(this SaveRouteRequest request) =>
        request.Stops!.Select(s => new StopData(s.Name!, s.Latitude!.Value, s.Longitude!.Value, s.ScheduledTime, s.Id)).ToList();
}
