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
