using System.Text.Json;
using FleetFlow.SharedKernel.Messaging;

namespace FleetFlow.Modules.Incidents.Infrastructure.Outbox;

/// <summary>
/// Evento de integración pendiente de entregar. Se guarda en la misma transacción que el cambio que lo produce,
/// así nunca se pierde un evento ni se publica uno de un cambio que no llegó a guardarse.
/// </summary>
internal sealed class OutboxMessage
{
    public const int MaxAttempts = 5;

    private OutboxMessage()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Nombre del tipo de evento (<c>IncidentReportedIntegrationEvent</c>...).</summary>
    public string Type { get; private set; } = string.Empty;

    /// <summary>Evento serializado en JSON.</summary>
    public string Content { get; private set; } = string.Empty;

    public DateTimeOffset OccurredAt { get; private set; }

    public DateTimeOffset? ProcessedAt { get; private set; }

    public int Attempts { get; private set; }

    public string? Error { get; private set; }

    public static OutboxMessage From<TEvent>(TEvent integrationEvent)
        where TEvent : IIntegrationEvent => new()
    {
        Id = integrationEvent.EventId,
        Type = typeof(TEvent).Name,
        Content = JsonSerializer.Serialize(integrationEvent, JsonSerializerOptions.Web),
        OccurredAt = integrationEvent.OccurredAt,
    };

    public void MarkProcessed(DateTimeOffset now)
    {
        ProcessedAt = now;
        Error = null;
    }

    /// <summary>Tras <see cref="MaxAttempts"/> fallos se deja de reintentar (queda con su error para revisarlo).</summary>
    public void MarkFailed(string error)
    {
        Attempts++;
        Error = error.Length > 2000 ? error[..2000] : error;
    }
}
