namespace FleetFlow.Modules.Routes.Contracts.Trips;

public static class TripStatuses
{
    public const string InProgress = "InProgress";
    public const string Finished = "Finished";
}

public static class PassengerTripStates
{
    public const string Pending = "Pending";
    public const string Boarded = "Boarded";
    public const string Alighted = "Alighted";
}

/// <summary>Subida o bajada de un pasajero. <paramref name="Kind"/>: <c>Boarded</c> o <c>Alighted</c>.</summary>
public sealed record RecordBoardingRequest(Guid PassengerId, string? Kind);

public sealed record TripPassengerDto(Guid PassengerId, string FullName, Guid StopId, int StopOrder, string State);

/// <summary>
/// Viaje con sus pasajeros. <c>InspectionStatus</c>: <see cref="TripInspectionStates"/> (spec 023).
/// Última posición conocida y su origen (<c>PositionSources</c>), null hasta la primera: el mapa del conductor (spec 027).
/// </summary>
public sealed record TripDto(
    Guid Id,
    Guid RouteId,
    string RouteName,
    Guid? VehicleId,
    Guid? DriverId,
    string Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt,
    IReadOnlyList<TripPassengerDto> Passengers,
    string InspectionStatus = TripInspectionStates.None,
    double? Latitude = null,
    double? Longitude = null,
    DateTimeOffset? PositionAt = null,
    string? PositionSource = null);

/// <summary>Viaje en curso con su última posición conocida (null hasta la primera) y su origen (<c>PositionSources</c>, spec 020).</summary>
public sealed record ActiveTripDto(
    Guid Id,
    Guid RouteId,
    string RouteName,
    Guid? VehicleId,
    Guid? DriverId,
    DateTimeOffset StartedAt,
    int PassengersOnBoard,
    double? Latitude = null,
    double? Longitude = null,
    DateTimeOffset? PositionAt = null,
    string? PositionSource = null);
