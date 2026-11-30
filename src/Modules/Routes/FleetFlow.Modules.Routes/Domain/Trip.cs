using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.SharedKernel.MultiTenancy;

namespace FleetFlow.Modules.Routes.Domain;

/// <summary>
/// Viaje de una ruta: lo inicia el conductor (o la oficina), registra subidas y bajadas y se finaliza.
/// Guarda una copia del vehículo y conductor asignados al iniciarlo.
/// </summary>
public sealed class Trip : ITenantOwned
{
    private readonly List<TripEvent> _events = [];

    private Trip()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid RouteId { get; private set; }

    public Guid? VehicleId { get; private set; }

    public Guid? DriverId { get; private set; }

    public string Status { get; private set; } = TripStatuses.InProgress;

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? FinishedAt { get; private set; }

    /// <summary>Última posición conocida (GPS simulado, spec 005). Null hasta el primer paso del simulador.</summary>
    public double? LastLatitude { get; private set; }

    public double? LastLongitude { get; private set; }

    public DateTimeOffset? LastPositionAt { get; private set; }

    public IReadOnlyList<TripEvent> Events => _events;

    public bool IsInProgress => Status == TripStatuses.InProgress;

    public static Trip Start(Route route, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        TenantId = route.TenantId,
        RouteId = route.Id,
        VehicleId = route.VehicleId,
        DriverId = route.DriverId,
        StartedAt = now,
    };

    /// <summary>Estado del pasajero en este viaje según su último evento.</summary>
    public string StateOf(Guid passengerId) =>
        _events.Where(e => e.PassengerId == passengerId).OrderBy(e => e.At).LastOrDefault()?.Kind switch
        {
            null => PassengerTripStates.Pending,
            var kind => kind,
        };

    public int PassengersOnBoard() =>
        _events.Select(e => e.PassengerId).Distinct().Count(p => StateOf(p) == PassengerTripStates.Boarded);

    /// <summary>Registra una subida o bajada. Devuelve un motivo si el orden Pending → Boarded → Alighted no se respeta.</summary>
    public string? Record(Guid passengerId, string kind, DateTimeOffset now)
    {
        if (!IsInProgress)
        {
            return "El viaje ya está finalizado.";
        }

        var expected = kind == PassengerTripStates.Boarded ? PassengerTripStates.Pending : PassengerTripStates.Boarded;
        var current = StateOf(passengerId);
        if (current != expected)
        {
            return $"El pasajero está en estado {current}: no se puede registrar {kind}.";
        }

        var @event = TripEvent.Create(Id, passengerId, kind, now);
        _events.Add(@event);
        return null;
    }

    public void MoveTo(double latitude, double longitude, DateTimeOffset at)
    {
        LastLatitude = latitude;
        LastLongitude = longitude;
        LastPositionAt = at;
    }

    public string? Finish(DateTimeOffset now)
    {
        if (!IsInProgress)
        {
            return "El viaje ya está finalizado.";
        }

        Status = TripStatuses.Finished;
        FinishedAt = now;
        return null;
    }
}

/// <summary>Subida o bajada de un pasajero en un viaje.</summary>
public sealed class TripEvent
{
    private TripEvent()
    {
    }

    public Guid Id { get; private set; }

    public Guid TripId { get; private set; }

    public Guid PassengerId { get; private set; }

    public string Kind { get; private set; } = string.Empty;

    public DateTimeOffset At { get; private set; }

    internal static TripEvent Create(Guid tripId, Guid passengerId, string kind, DateTimeOffset at) => new()
    {
        Id = Guid.CreateVersion7(),
        TripId = tripId,
        PassengerId = passengerId,
        Kind = kind,
        At = at,
    };
}
