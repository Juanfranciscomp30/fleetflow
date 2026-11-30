namespace FleetFlow.Modules.Routes.Contracts.Tracking;

/// <summary>Hub SignalR de posiciones en tiempo real (spec 007).</summary>
public static class TrackingHubContract
{
    public const string Path = "/hubs/tracking";

    /// <summary>Mensaje que reciben los clientes con un <see cref="TripPositionDto"/>.</summary>
    public const string PositionUpdated = "PositionUpdated";
}

/// <summary>Posición de un viaje en curso. <paramref name="NextStopName"/> es null cuando ya está en la última parada.</summary>
public sealed record TripPositionDto(
    Guid TripId,
    Guid RouteId,
    string RouteName,
    Guid? VehicleId,
    double Latitude,
    double Longitude,
    DateTimeOffset At,
    int PassengersOnBoard,
    string? NextStopName);
