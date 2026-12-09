using FleetFlow.SharedKernel.Messaging;

namespace FleetFlow.Modules.Routes.Contracts.Tracking;

/// <summary>
/// Enlace de seguimiento recién generado (spec 021). La URL es relativa: <c>/seguimiento/{token}</c>.
/// <paramref name="ExpiresOn"/> (spec 028) es el último día del curso en que vale: el 30 de junio.
/// </summary>
public sealed record TrackingLinkDto(string Url, DateOnly ExpiresOn = default);

/// <summary>Contacto de la familia de un pasajero (spec 021). <paramref name="NotifyBoarding"/> envía un correo al subir y bajar.</summary>
public sealed record SaveFamilyContactRequest(string? Email, bool NotifyBoarding);

public static class PublicTripStatuses
{
    public const string NoTrip = "NoTrip";
    public const string InProgress = "InProgress";
    public const string Finished = "Finished";
}

/// <summary>Posición del autobús para la familia: solo viaja si está cerca de su parada y es reciente.</summary>
public sealed record PublicBusPositionDto(double Latitude, double Longitude, DateTimeOffset At);

/// <summary>
/// Lo que ve la familia en <c>/seguimiento/{token}</c> (spec 021). Sin apellidos, otros pasajeros, matrícula ni conductor.
/// <paramref name="Notice"/>: aviso de retraso (spec 025). <paramref name="PassengerStatus"/> usa <c>PassengerTripStates</c>. <paramref name="SignalLost"/>: viaje en curso
/// sin posición o con la última de hace más de 2 minutos ("Sin señal del autobús").
/// </summary>
public sealed record PublicTrackingDto(
    string PassengerFirstName,
    string RouteName,
    string StopName,
    string TripStatus,
    string PassengerStatus,
    int? EtaMinutes,
    PublicBusPositionDto? Bus,
    DateTimeOffset? LastUpdateAt,
    string CompanyName,
    DateTimeOffset? BoardedAt,
    DateTimeOffset? AlightedAt,
    bool SignalLost = false,
    PublicNoticeDto? Notice = null);

/// <summary>Último aviso de la oficina a las familias de la ruta (spec 025), mientras su incidencia siga abierta o en curso.</summary>
public sealed record PublicNoticeDto(string Message, int? DelayMinutes, DateTimeOffset At);

/// <summary>
/// Un pasajero ha subido o bajado (spec 021). Lo publica Routes por Outbox; Notifications avisa por correo a la familia
/// si <paramref name="NotifyBoarding"/> y hay <paramref name="FamilyEmail"/>. <paramref name="Kind"/>: <c>Boarded</c> o <c>Alighted</c>.
/// </summary>
public sealed record PassengerBoardingChangedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid TenantId,
    Guid PassengerId,
    Guid TripId,
    string Kind,
    DateTimeOffset At,
    string PassengerFirstName,
    string? FamilyEmail,
    bool NotifyBoarding) : IIntegrationEvent;