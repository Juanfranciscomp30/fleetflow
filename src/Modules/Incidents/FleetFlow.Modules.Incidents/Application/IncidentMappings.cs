using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Incidents.Domain;

namespace FleetFlow.Modules.Incidents.Application;

/// <summary>Mapeo manual entidad → DTO (sin AutoMapper).</summary>
internal static class IncidentMappings
{
    /// <param name="canManage">False para el conductor: no puede cambiar estados, así que no se le ofrecen transiciones.</param>
    public static IncidentDto ToDto(this Incident incident, bool canManage) => new(
        incident.Id,
        incident.Type,
        incident.Title,
        incident.Description,
        incident.Status,
        incident.VehicleId,
        incident.RouteId,
        incident.ReportedBy,
        incident.ReportedAt,
        incident.History
            .OrderBy(c => c.ChangedAt)
            .Select(c => new IncidentStatusChangeDto(c.From, c.To, c.Comment, c.ChangedBy, c.ChangedAt))
            .ToList(),
        canManage ? Incident.AllowedTransitionsFrom(incident.Status) : []);
}
