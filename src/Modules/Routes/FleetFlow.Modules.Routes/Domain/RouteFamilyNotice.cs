using FleetFlow.SharedKernel.MultiTenancy;

namespace FleetFlow.Modules.Routes.Domain;

/// <summary>
/// Copia en Routes del aviso de retraso a las familias de una ruta (spec 025), para el banner del enlace de seguimiento.
/// Llega por el Outbox de Incidents. Si se muestra o no lo decide el estado actual de la incidencia, que se pregunta
/// a Incidents en el momento (así no depende del orden de los eventos).
/// </summary>
public sealed class RouteFamilyNotice : ITenantOwned
{
    private RouteFamilyNotice()
    {
    }

    /// <summary>El EventId del evento: así recibir dos veces el mismo evento no duplica el aviso.</summary>
    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid RouteId { get; private set; }

    public Guid IncidentId { get; private set; }

    public string Message { get; private set; } = string.Empty;

    public int? DelayMinutes { get; private set; }

    public DateTimeOffset At { get; private set; }

    public static RouteFamilyNotice Create(
        Guid id, Guid tenantId, Guid routeId, Guid incidentId, string message, int? delayMinutes, DateTimeOffset at) => new()
        {
            Id = id,
            TenantId = tenantId,
            RouteId = routeId,
            IncidentId = incidentId,
            Message = message,
            DelayMinutes = delayMinutes,
            At = at,
        };
}