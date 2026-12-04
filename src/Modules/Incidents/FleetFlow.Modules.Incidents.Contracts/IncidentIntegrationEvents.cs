using FleetFlow.SharedKernel.Messaging;

namespace FleetFlow.Modules.Incidents.Contracts;

/// <summary>Se ha reportado una incidencia. Lo publica Incidents por Outbox.</summary>
public sealed record IncidentReportedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid TenantId,
    Guid IncidentId,
    IncidentType Type,
    string Title,
    Guid? VehicleId,
    Guid? RouteId) : IIntegrationEvent;

/// <summary>Una incidencia ha cambiado de estado. Lo publica Incidents por Outbox.</summary>
public sealed record IncidentStatusChangedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid TenantId,
    Guid IncidentId,
    IncidentStatus From,
    IncidentStatus To) : IIntegrationEvent;

/// <summary>
/// La oficina ha avisado a las familias de la ruta de una incidencia (spec 025). Lo publica Incidents por Outbox:
/// Routes lo guarda para el banner del enlace de seguimiento y Notifications envía un correo a cada familia.
/// </summary>
public sealed record FamilyNoticeRequestedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid TenantId,
    Guid IncidentId,
    Guid RouteId,
    string Message,
    int? DelayMinutes) : IIntegrationEvent;
