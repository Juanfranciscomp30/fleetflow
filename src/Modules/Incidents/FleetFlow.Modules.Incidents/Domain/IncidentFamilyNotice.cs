using FleetFlow.SharedKernel.MultiTenancy;

namespace FleetFlow.Modules.Incidents.Domain;

/// <summary>Aviso de la oficina a las familias de la ruta de una incidencia (spec 025). Registro de quién avisó y cuándo.</summary>
public sealed class IncidentFamilyNotice : ITenantOwned
{
    public const int MinMessageLength = 10;
    public const int MaxMessageLength = 500;
    public const int MinDelayMinutes = 5;
    public const int MaxDelayMinutes = 180;

    /// <summary>Antirráfaga: como mucho un aviso por incidencia en este intervalo.</summary>
    public static readonly TimeSpan MinInterval = TimeSpan.FromMinutes(15);

    private IncidentFamilyNotice()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid IncidentId { get; private set; }

    public string Message { get; private set; } = string.Empty;

    public int? DelayMinutes { get; private set; }

    public string SentBy { get; private set; } = string.Empty;

    public DateTimeOffset SentAt { get; private set; }

    public static IncidentFamilyNotice Create(Incident incident, string message, int? delayMinutes, string sentBy, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        TenantId = incident.TenantId,
        IncidentId = incident.Id,
        Message = message.Trim(),
        DelayMinutes = delayMinutes,
        SentBy = sentBy,
        SentAt = now,
    };
}