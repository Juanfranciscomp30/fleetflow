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
    private readonly List<TripPassenger> _passengers = [];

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

    /// <summary>Última posición conocida (simulador, spec 007, o móvil del conductor, spec 020). Null hasta la primera.</summary>
    public double? LastLatitude { get; private set; }

    public double? LastLongitude { get; private set; }

    public DateTimeOffset? LastPositionAt { get; private set; }

    /// <summary>Origen de la última posición: <c>PositionSources.Simulated</c> o <c>Device</c> (spec 020).</summary>
    public string? LastPositionSource { get; private set; }

    public IReadOnlyList<TripEvent> Events => _events;

    /// <summary>Pasajeros que tenía la ruta al iniciar el viaje: el histórico no cambia aunque luego cambie la ruta.</summary>
    public IReadOnlyList<TripPassenger> Passengers => _passengers;

    public bool IsInProgress => Status == TripStatuses.InProgress;

    public static Trip Start(Route route, IEnumerable<Passenger> passengers, DateTimeOffset now)
    {
        var trip = new Trip
        {
            Id = Guid.CreateVersion7(),
            TenantId = route.TenantId,
            RouteId = route.Id,
            VehicleId = route.VehicleId,
            DriverId = route.DriverId,
            StartedAt = now,
        };
        var stopOrders = route.Stops.ToDictionary(s => s.Id, s => s.Order);
        trip._passengers.AddRange(passengers.Select(p =>
            new TripPassenger(p.Id, p.FullName, p.StopId, stopOrders.GetValueOrDefault(p.StopId))));
        return trip;
    }

    public bool HasPassenger(Guid passengerId) => _passengers.Any(p => p.PassengerId == passengerId);

    /// <summary>
    /// Estado del pasajero en este viaje. Como solo se admite Pending → Boarded → Alighted, basta con saber
    /// qué eventos tiene (no depende de la hora del reloj ni del orden en que se lean).
    /// </summary>
    public string StateOf(Guid passengerId)
    {
        var kinds = _events.Where(e => e.PassengerId == passengerId).Select(e => e.Kind).ToHashSet();
        return kinds.Contains(PassengerTripStates.Alighted) ? PassengerTripStates.Alighted
            : kinds.Contains(PassengerTripStates.Boarded) ? PassengerTripStates.Boarded
            : PassengerTripStates.Pending;
    }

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

        var @event = TripEvent.Create(TenantId, Id, passengerId, kind, now);
        _events.Add(@event);
        return null;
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

/// <summary>Pasajero de un viaje, copiado de la ruta al iniciarlo (tipo propio del viaje).</summary>
public sealed record TripPassenger(Guid PassengerId, string FullName, Guid StopId, int StopOrder);

/// <summary>Subida o bajada de un pasajero en un viaje.</summary>
public sealed class TripEvent : ITenantOwned
{
    private TripEvent()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid TripId { get; private set; }

    public Guid PassengerId { get; private set; }

    public string Kind { get; private set; } = string.Empty;

    public DateTimeOffset At { get; private set; }

    internal static TripEvent Create(Guid tenantId, Guid tripId, Guid passengerId, string kind, DateTimeOffset at) => new()
    {
        Id = Guid.CreateVersion7(),
        TenantId = tenantId,
        TripId = tripId,
        PassengerId = passengerId,
        Kind = kind,
        At = at,
    };
}
