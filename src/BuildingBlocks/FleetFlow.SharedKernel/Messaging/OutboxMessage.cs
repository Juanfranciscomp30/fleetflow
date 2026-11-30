using System.Text.Json;

namespace FleetFlow.SharedKernel.Messaging;

/// <summary>
/// Evento de integración pendiente de entregar. Se guarda en la tabla <c>outbox_messages</c> del esquema del módulo
/// que lo emite, en la misma transacción que el cambio de negocio: si el cambio se guarda, el evento también.
/// </summary>
public sealed class OutboxMessage
{
    public const int MaxAttempts = 5;

    private OutboxMessage()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Tipo del evento: "Namespace.Tipo, Ensamblado".</summary>
    public string Type { get; private set; } = null!;

    /// <summary>Evento serializado en JSON.</summary>
    public string Content { get; private set; } = null!;

    public DateTimeOffset OccurredAt { get; private set; }

    public DateTimeOffset? ProcessedAt { get; private set; }

    public int Attempts { get; private set; }

    public string? Error { get; private set; }

    public static OutboxMessage From(IIntegrationEvent integrationEvent)
    {
        var type = integrationEvent.GetType();
        return new OutboxMessage
        {
            Id = integrationEvent.EventId,
            Type = $"{type.FullName}, {type.Assembly.GetName().Name}",
            Content = JsonSerializer.Serialize(integrationEvent, type, JsonOptions),
            OccurredAt = integrationEvent.OccurredAt,
        };
    }

    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    internal void MarkProcessed(DateTimeOffset now)
    {
        ProcessedAt = now;
        Error = null;
    }

    internal void MarkFailed(string error)
    {
        Attempts++;
        Error = error.Length > 2000 ? error[..2000] : error;
    }
}
