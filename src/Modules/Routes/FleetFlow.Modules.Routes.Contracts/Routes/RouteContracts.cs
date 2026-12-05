namespace FleetFlow.Modules.Routes.Contracts.Routes;

/// <summary>Parada en una petición de alta/edición. Si lleva <paramref name="Id"/> de una parada existente, se conserva.</summary>
public sealed record SaveStopRequest(string? Name, double? Latitude, double? Longitude, TimeOnly? ScheduledTime = null, Guid? Id = null);

/// <summary>
/// Alta o edición completa de una ruta. El orden de <paramref name="Stops"/> es el orden de paso.
/// <paramref name="Version"/> es la <see cref="RouteDto.Version"/> que se editó: si la ruta ha cambiado desde entonces, 409.
/// </summary>
public sealed record SaveRouteRequest(string? Name, IReadOnlyList<SaveStopRequest>? Stops, uint? Version = null);

/// <summary>Asignación de vehículo (Fleet) y conductor (usuario de Tenants). <c>null</c> quita la asignación.</summary>
public sealed record AssignRouteRequest(Guid? VehicleId, Guid? DriverId, uint? Version = null);

public sealed record StopDto(Guid Id, int Order, string Name, double Latitude, double Longitude, TimeOnly? ScheduledTime);

/// <summary>
/// Ruta con sus paradas. <paramref name="Version"/> sirve para detectar ediciones simultáneas.
/// <paramref name="AccessibilityWarning"/>: el vehículo asignado tiene menos plazas de silla que pasajeros que las necesitan (spec 026).
/// </summary>
public sealed record RouteDto(Guid Id, string Name, Guid? VehicleId, Guid? DriverId, IReadOnlyList<StopDto> Stops, uint Version, bool AccessibilityWarning = false);

/// <summary>Resumen de una ruta para el listado. <paramref name="AccessibilityWarning"/>: como en <see cref="RouteDto"/> (spec 026).</summary>
public sealed record RouteSummaryDto(Guid Id, string Name, int StopCount, Guid? VehicleId, Guid? DriverId, bool AccessibilityWarning = false);
