using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Incidents.Domain;
using FleetFlow.Modules.Incidents.Infrastructure.Persistence;
using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.SharedKernel.Messaging;
using Microsoft.EntityFrameworkCore;
using OutboxMessage = FleetFlow.Modules.Incidents.Infrastructure.Outbox.OutboxMessage;

namespace FleetFlow.Modules.Incidents.Integration;

/// <summary>
/// Spec 023: una revisión de salida con fallos abre una incidencia <c>Breakdown</c> con el vehículo y la ruta del viaje.
/// Llega por el Outbox de Routes, fuera de una petición HTTP: la empresa sale del evento. Idempotente: la incidencia
/// toma el Id del evento, así que una segunda entrega no crea otra.
/// </summary>
internal sealed class TripInspectionFailedHandler(IncidentsDbContext db) : IIntegrationEventHandler<TripInspectionFailedIntegrationEvent>
{
    private const string TitlePrefix = "Revisión de salida: ";

    public async Task HandleAsync(TripInspectionFailedIntegrationEvent integrationEvent, CancellationToken ct)
    {
        if (integrationEvent.FailedItems.Count == 0
            || await db.Incidents.IgnoreQueryFilters().AnyAsync(i => i.Id == integrationEvent.EventId, ct))
        {
            return;
        }

        var title = Truncate(TitlePrefix + string.Join(", ", integrationEvent.FailedItems.Select(i => i.Label)), Incident.MaxTitleLength);
        var description = Truncate(
            string.Join('\n', integrationEvent.FailedItems.Select(i => $"{i.Label}: {i.Note}")), Incident.MaxDescriptionLength);

        var incident = Incident.Report(
            integrationEvent.EventId,
            integrationEvent.TenantId,
            IncidentType.Breakdown,
            title,
            description,
            integrationEvent.VehicleId,
            integrationEvent.RouteId,
            integrationEvent.DriverId.ToString(),
            integrationEvent.OccurredAt);
        db.Incidents.Add(incident);
        // Igual que un reporte a mano: el resto de módulos se enteran por el Outbox de Incidents.
        db.OutboxMessages.Add(OutboxMessage.From(new IncidentReportedIntegrationEvent(
            Guid.CreateVersion7(integrationEvent.OccurredAt),
            integrationEvent.OccurredAt,
            incident.TenantId,
            incident.Id,
            incident.Type,
            incident.Title,
            incident.VehicleId,
            incident.RouteId)));
        await db.SaveChangesAsync(ct);
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..(max - 1)] + "…";
}
