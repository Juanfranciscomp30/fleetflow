using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Incidents.Domain;
using FleetFlow.Modules.Incidents.Infrastructure.Persistence;
using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.SharedKernel.Messaging;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OutboxMessage = FleetFlow.Modules.Incidents.Infrastructure.Outbox.OutboxMessage;

namespace FleetFlow.Modules.Incidents.Integration;

/// <summary>
/// Spec 023: una revisión de salida con fallos abre una incidencia <c>Breakdown</c> con el vehículo y la ruta del viaje.
/// Llega por el Outbox de Routes, fuera de una petición HTTP: la empresa sale del evento. Idempotente: la incidencia
/// toma el Id del evento, así que una segunda entrega choca con la clave primaria y no crea otra.
/// </summary>
internal sealed class TripInspectionFailedHandler(IncidentsDbContext db) : IIntegrationEventHandler<TripInspectionFailedIntegrationEvent>
{
    private const string TitlePrefix = "Revisión de salida: ";

    public async Task HandleAsync(TripInspectionFailedIntegrationEvent integrationEvent, CancellationToken ct)
    {
        if (integrationEvent.FailedItems.Count == 0)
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
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            // El Outbox entrega un lote entero en el mismo scope: se suelta lo que no se pudo guardar para que el
            // siguiente evento del lote no vuelva a intentar insertarlo.
            db.ChangeTracker.Clear();
            if (ex.InnerException is not PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                throw;
            }

            // Segunda entrega del mismo evento: la incidencia (con el EventId como Id) ya existe. Sin IgnoreQueryFilters:
            // aquí no hay empresa en contexto y el filtro global ocultaría la incidencia.
        }
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..(max - 1)] + "…";
}
