using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.SharedKernel.MultiTenancy;

namespace FleetFlow.Modules.Incidents.Domain;

/// <summary>Resultado de intentar un cambio de estado.</summary>
public enum TransitionOutcome
{
    Ok,
    InvalidTransition,
    CommentRequired,
}

/// <summary>Incidencia de una empresa (avería, retraso, accidente, pasajero) con su máquina de estados (spec 005).</summary>
public sealed class Incident : ITenantOwned
{
    private Incident()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public IncidentType Type { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public Guid? VehicleId { get; private set; }

    public Guid? RouteId { get; private set; }

    public IncidentStatus Status { get; private set; }

    public string ReportedBy { get; private set; } = string.Empty;

    public DateTimeOffset ReportedAt { get; private set; }

    public IReadOnlyList<IncidentStatusChange> History => throw new NotImplementedException();

    public static Incident Report(
        Guid tenantId, IncidentType type, string title, string? description, Guid? vehicleId, Guid? routeId, string reportedBy, DateTimeOffset now) =>
        throw new NotImplementedException();

    /// <summary>Estados a los que se puede pasar desde <paramref name="from"/>.</summary>
    public static IReadOnlyList<IncidentStatus> AllowedTransitionsFrom(IncidentStatus from) => throw new NotImplementedException();

    public TransitionOutcome ChangeStatus(IncidentStatus to, string? comment, string changedBy, DateTimeOffset now) =>
        throw new NotImplementedException();
}
