namespace FleetFlow.Modules.Routes.Contracts.Passengers;

public sealed record SavePassengerRequest(string? FullName, Guid StopId);

/// <summary>Pasajero de una ruta. Spec 021: contacto de la familia y si tiene enlace de seguimiento activo.</summary>
public sealed record PassengerDto(
    Guid Id,
    Guid RouteId,
    string FullName,
    Guid StopId,
    int StopOrder,
    string StopName,
    string? FamilyEmail = null,
    bool NotifyBoarding = false,
    bool HasTrackingLink = false);
