namespace FleetFlow.Modules.Routes.Contracts.Passengers;

/// <summary>
/// Alta o edición de un pasajero. <paramref name="NeedsWheelchairSpace"/>: va en silla de ruedas (spec 026);
/// si no se envía, en el alta es <c>false</c> y en la edición se conserva el valor actual.
/// </summary>
public sealed record SavePassengerRequest(string? FullName, Guid StopId, bool? NeedsWheelchairSpace = null);

/// <summary>Pasajero de una ruta. Spec 021: contacto de la familia y si tiene enlace de seguimiento activo. Spec 026: si necesita plaza de silla de ruedas.</summary>
public sealed record PassengerDto(
    Guid Id,
    Guid RouteId,
    string FullName,
    Guid StopId,
    int StopOrder,
    string StopName,
    string? FamilyEmail = null,
    bool NotifyBoarding = false,
    bool HasTrackingLink = false,
    bool NeedsWheelchairSpace = false);
