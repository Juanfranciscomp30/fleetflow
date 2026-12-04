using FleetFlow.SharedKernel.Messaging;

namespace FleetFlow.Modules.Routes.Contracts.Trips;

/// <summary>Puntos fijos de la revisión de salida (spec 023). La clave es estable; el texto es el que ve el conductor.</summary>
public static class InspectionItems
{
    public const string Lights = "lights";
    public const string Tires = "tires";
    public const string Brakes = "brakes";
    public const string Mirrors = "mirrors";
    public const string Cleanliness = "cleanliness";
    public const string FireExtinguisher = "fireExtinguisher";
    public const string FirstAidKit = "firstAidKit";
    public const string SeatBelts = "seatBelts";

    /// <summary>Longitud máxima de la nota de un punto con fallo.</summary>
    public const int MaxNoteLength = 200;

    /// <summary>Los 8 puntos en el orden en que se muestran (array: una expresión de colección genera un tipo interno que confunde a los tests de arquitectura).</summary>
    public static readonly IReadOnlyList<InspectionItemDefinitionDto> All = new InspectionItemDefinitionDto[]
    {
        new(Lights, "Luces"),
        new(Tires, "Neumáticos"),
        new(Brakes, "Frenos"),
        new(Mirrors, "Retrovisores"),
        new(Cleanliness, "Limpieza"),
        new(FireExtinguisher, "Extintor"),
        new(FirstAidKit, "Botiquín"),
        new(SeatBelts, "Cinturones"),
    };

    /// <summary>Texto en español de una clave (la propia clave si no se conoce).</summary>
    public static string LabelOf(string key) => All.FirstOrDefault(i => i.Key == key)?.Label ?? key;
}

/// <summary>Estado de la revisión de un viaje, tal como sale en <see cref="TripDto.InspectionStatus"/>.</summary>
public static class TripInspectionStates
{
    /// <summary>Viaje iniciado por la oficina sin revisión ("Sin revisión").</summary>
    public const string None = "None";

    /// <summary>Revisión enviada con los 8 puntos en OK.</summary>
    public const string Ok = "Ok";

    /// <summary>Revisión enviada con algún fallo (se ha avisado al taller).</summary>
    public const string WithFailures = "WithFailures";
}

/// <summary>Un punto de la lista: clave y texto en español.</summary>
public sealed record InspectionItemDefinitionDto(string Key, string Label);

/// <summary>Cuerpo opcional de POST /api/routes/{id}/trips (spec 023). Si lo inicia un Driver, <c>Inspection</c> es obligatoria.</summary>
public sealed record StartTripRequest(TripInspectionRequest? Inspection);

/// <summary>Revisión de salida: los 8 puntos una sola vez.</summary>
public sealed record TripInspectionRequest(IReadOnlyList<InspectionItemRequest>? Items);

/// <summary>Un punto revisado. <c>Note</c> es obligatoria (máx. 200) si <c>Ok</c> es false.</summary>
public sealed record InspectionItemRequest(string? Key, bool Ok, string? Note = null);

/// <summary>Un punto de una revisión guardada.</summary>
public sealed record InspectionItemDto(string Key, string Label, bool Ok, string? Note);

/// <summary>Revisión de salida de un viaje: quién la hizo, a qué hora y los 8 puntos.</summary>
public sealed record TripInspectionDto(
    Guid TripId,
    Guid DriverId,
    Guid? VehicleId,
    DateTimeOffset SubmittedAt,
    bool HasFailures,
    IReadOnlyList<InspectionItemDto> Items);

/// <summary>Punto que el conductor marcó como fallo, con su nota.</summary>
public sealed record FailedInspectionItem(string Key, string Label, string Note);

/// <summary>
/// La revisión de salida de un viaje tiene fallos (spec 023). Lo publica Routes por Outbox; Incidents crea una incidencia
/// <c>Breakdown</c> con el vehículo y la ruta del viaje. <paramref name="DriverId"/>: quién hizo la revisión.
/// </summary>
public sealed record TripInspectionFailedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid TenantId,
    Guid TripId,
    Guid? VehicleId,
    Guid RouteId,
    Guid DriverId,
    IReadOnlyList<FailedInspectionItem> FailedItems) : IIntegrationEvent;
