using System.Text.Json.Serialization;

namespace FleetFlow.Modules.Incidents.Contracts;

/// <summary>Tipo de incidencia. Se serializa por nombre (<c>"Breakdown"</c>...).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<IncidentType>))]
public enum IncidentType
{
    Breakdown,
    Delay,
    Accident,
    Passenger,
}

/// <summary>Estado de una incidencia. Transiciones válidas en la spec 005.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<IncidentStatus>))]
public enum IncidentStatus
{
    Open,
    InProgress,
    Resolved,
    Closed,
}

/// <summary>Cuerpo del reporte (POST /api/incidents). No lleva TenantId: sale del JWT. <c>Type</c> admite null para validar "obligatorio".</summary>
public sealed record ReportIncidentRequest(IncidentType? Type, string? Title, string? Description, Guid? VehicleId, Guid? RouteId);

/// <summary>Cuerpo del cambio de estado (POST /api/incidents/{id}/status).</summary>
public sealed record ChangeIncidentStatusRequest(IncidentStatus? Status, string? Comment);

/// <summary>Fila del listado.</summary>
public sealed record IncidentSummaryDto(
    Guid Id,
    IncidentType Type,
    string Title,
    IncidentStatus Status,
    Guid? VehicleId,
    Guid? RouteId,
    string ReportedBy,
    DateTimeOffset ReportedAt);

/// <summary>Un cambio de estado del historial.</summary>
public sealed record IncidentStatusChangeDto(IncidentStatus From, IncidentStatus To, string? Comment, string ChangedBy, DateTimeOffset ChangedAt);

/// <summary>Detalle con historial y las transiciones que admite ahora (para pintar los botones).</summary>
public sealed record IncidentDto(
    Guid Id,
    IncidentType Type,
    string Title,
    string? Description,
    IncidentStatus Status,
    Guid? VehicleId,
    Guid? RouteId,
    string ReportedBy,
    DateTimeOffset ReportedAt,
    IReadOnlyList<IncidentStatusChangeDto> History,
    IReadOnlyList<IncidentStatus> AllowedTransitions);

/// <summary>Aviso a las familias de la ruta de una incidencia (spec 025, POST /api/incidents/{id}/family-notice).</summary>
public sealed record SendFamilyNoticeRequest(string? Message, int? DelayMinutes);

/// <summary>Respuesta 202 del aviso: a cuántas familias (pasajeros con correo) se va a enviar.</summary>
public sealed record FamilyNoticeSentDto(int Recipients);

/// <summary>
/// Qué incidencias siguen abiertas o en curso (spec 025: el banner del enlace de la familia solo se ve mientras tanto).
/// Recibe la empresa de forma explícita porque lo usa la página pública, que no tiene JWT.
/// </summary>
public interface IIncidentStatusDirectory
{
    /// <summary>Las de <paramref name="incidentIds"/> que son de esa empresa y están <c>Open</c> o <c>InProgress</c>.</summary>
    Task<IReadOnlySet<Guid>> ActiveAmongAsync(Guid tenantId, IReadOnlyCollection<Guid> incidentIds, CancellationToken ct);
}