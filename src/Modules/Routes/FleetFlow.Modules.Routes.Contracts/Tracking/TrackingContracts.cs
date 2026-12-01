namespace FleetFlow.Modules.Routes.Contracts.Tracking;

/// <summary>Hub SignalR de posiciones en tiempo real (spec 007).</summary>
public static class TrackingHubContract
{
    public const string Path = "/hubs/tracking";

    /// <summary>Mensaje que reciben los clientes con un <see cref="TripPositionDto"/>.</summary>
    public const string PositionUpdated = "PositionUpdated";
}

/// <summary>Origen de la última posición de un viaje (spec 020).</summary>
public static class PositionSources
{
    /// <summary>Calculada por el simulador (spec 007).</summary>
    public const string Simulated = "Simulated";

    /// <summary>Enviada por el GPS del móvil del conductor.</summary>
    public const string Device = "Device";
}

/// <summary>Posición del GPS del móvil del conductor (spec 020). <paramref name="At"/>: hora de la lectura en el móvil.</summary>
public sealed record DevicePositionRequest(double Latitude, double Longitude, double AccuracyMeters, DateTimeOffset At);

/// <summary>
/// Posición de un viaje en curso. <paramref name="NextStopName"/> es null cuando ya está en la última parada.
/// <paramref name="Source"/>: <see cref="PositionSources"/>.
/// </summary>
public sealed record TripPositionDto(
    Guid TripId,
    Guid RouteId,
    string RouteName,
    Guid? VehicleId,
    double Latitude,
    double Longitude,
    DateTimeOffset At,
    int PassengersOnBoard,
    string? NextStopName,
    string Source = PositionSources.Simulated);
