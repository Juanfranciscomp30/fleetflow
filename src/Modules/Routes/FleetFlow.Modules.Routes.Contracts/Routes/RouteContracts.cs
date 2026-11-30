namespace FleetFlow.Modules.Routes.Contracts.Routes;

/// <summary>Parada en una petición de alta/edición. Si lleva <paramref name="Id"/> de una parada existente, se conserva.</summary>
public sealed record SaveStopRequest(string? Name, double? Latitude, double? Longitude, TimeOnly? ScheduledTime = null, Guid? Id = null);

/// <summary>Alta o edición completa de una ruta. El orden de <paramref name="Stops"/> es el orden de paso.</summary>
public sealed record SaveRouteRequest(string? Name, IReadOnlyList<SaveStopRequest>? Stops);

/// <summary>Asignación de vehículo (Fleet) y conductor (usuario de Tenants). <c>null</c> quita la asignación.</summary>
public sealed record AssignRouteRequest(Guid? VehicleId, Guid? DriverId);

public sealed record StopDto(Guid Id, int Order, string Name, double Latitude, double Longitude, TimeOnly? ScheduledTime);

public sealed record RouteDto(Guid Id, string Name, Guid? VehicleId, Guid? DriverId, IReadOnlyList<StopDto> Stops);

public sealed record RouteSummaryDto(Guid Id, string Name, int StopCount, Guid? VehicleId, Guid? DriverId);
