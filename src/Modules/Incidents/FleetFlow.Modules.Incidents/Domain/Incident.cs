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
    public const int MaxTitleLength = 120;
    public const int MaxDescriptionLength = 2000;
    public const int MaxCommentLength = 2000;

    /// <summary>Transiciones válidas: Open → InProgress | Closed; InProgress → Resolved; Resolved → Closed | InProgress (reabrir). Closed es final.</summary>
    private static readonly Dictionary<IncidentStatus, IncidentStatus[]> Transitions = new()
    {
        [IncidentStatus.Open] = [IncidentStatus.InProgress, IncidentStatus.Closed],
        [IncidentStatus.InProgress] = [IncidentStatus.Resolved],
        [IncidentStatus.Resolved] = [IncidentStatus.Closed, IncidentStatus.InProgress],
        [IncidentStatus.Closed] = [],
    };

    private readonly List<IncidentStatusChange> _history = [];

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

    /// <summary>Cambios de estado en orden cronológico.</summary>
    public IReadOnlyList<IncidentStatusChange> History => _history;

    public static Incident Report(
        Guid tenantId, IncidentType type, string title, string? description, Guid? vehicleId, Guid? routeId, string reportedBy, DateTimeOffset now) =>
        Report(Guid.CreateVersion7(now), tenantId, type, title, description, vehicleId, routeId, reportedBy, now);

    /// <summary>Con un Id dado: las incidencias que nacen de un evento usan el Id del evento, así no se crean dos veces.</summary>
    public static Incident Report(
        Guid id, Guid tenantId, IncidentType type, string title, string? description, Guid? vehicleId, Guid? routeId, string reportedBy, DateTimeOffset now) => new()
    {
        Id = id,
        TenantId = tenantId,
        Type = type,
        Title = title.Trim(),
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
        VehicleId = vehicleId,
        RouteId = routeId,
        Status = IncidentStatus.Open,
        ReportedBy = reportedBy,
        ReportedAt = now,
    };

    /// <summary>Estados a los que se puede pasar desde <paramref name="from"/>.</summary>
    public static IReadOnlyList<IncidentStatus> AllowedTransitionsFrom(IncidentStatus from) =>
        Transitions.TryGetValue(from, out var to) ? to : [];

    public TransitionOutcome ChangeStatus(IncidentStatus to, string? comment, string changedBy, DateTimeOffset now)
    {
        if (!AllowedTransitionsFrom(Status).Contains(to))
        {
            return TransitionOutcome.InvalidTransition;
        }

        var trimmedComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (to == IncidentStatus.Resolved && trimmedComment is null)
        {
            return TransitionOutcome.CommentRequired;
        }

        _history.Add(new IncidentStatusChange(Status, to, trimmedComment, changedBy, now));
        Status = to;
        return TransitionOutcome.Ok;
    }
}
