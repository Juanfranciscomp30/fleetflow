using FleetFlow.Modules.Incidents.Contracts;

namespace FleetFlow.Modules.Incidents.Domain;

/// <summary>Registro del historial: quién cambió el estado, de cuál a cuál, cuándo y por qué.</summary>
public sealed class IncidentStatusChange
{
    private IncidentStatusChange()
    {
    }

    internal IncidentStatusChange(IncidentStatus from, IncidentStatus to, string? comment, string changedBy, DateTimeOffset changedAt)
    {
        Id = Guid.CreateVersion7();
        From = from;
        To = to;
        Comment = comment;
        ChangedBy = changedBy;
        ChangedAt = changedAt;
    }

    public Guid Id { get; private set; }

    public IncidentStatus From { get; private set; }

    public IncidentStatus To { get; private set; }

    public string? Comment { get; private set; }

    public string ChangedBy { get; private set; } = string.Empty;

    public DateTimeOffset ChangedAt { get; private set; }
}
