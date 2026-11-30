using FleetFlow.Modules.Incidents.Contracts;

namespace FleetFlow.Modules.Incidents.Application;

internal enum IncidentFailure
{
    None,
    Invalid,
    NotFound,
    InvalidTransition,
}

/// <summary>Resultado de un caso de uso de incidencias. Los endpoints lo traducen a códigos HTTP.</summary>
internal sealed record IncidentResult(IncidentFailure Failure, IncidentDto? Incident = null, Dictionary<string, string[]>? Errors = null)
{
    public static readonly IncidentResult NotFound = new(IncidentFailure.NotFound);

    public static IncidentResult Ok(IncidentDto incident) => new(IncidentFailure.None, incident);

    public static IncidentResult Invalid(Dictionary<string, string[]> errors) => new(IncidentFailure.Invalid, Errors: errors);

    public static IncidentResult InvalidTransition(IncidentDto current) => new(IncidentFailure.InvalidTransition, current);
}
