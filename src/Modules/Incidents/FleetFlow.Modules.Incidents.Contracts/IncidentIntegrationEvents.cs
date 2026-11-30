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
