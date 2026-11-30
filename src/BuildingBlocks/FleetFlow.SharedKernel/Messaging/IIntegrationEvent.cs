namespace FleetFlow.SharedKernel.Messaging;

/// <summary>
/// Evento de integración entre módulos. Se publica por Outbox (en la misma transacción que el cambio)
/// y se entrega a los <see cref="IIntegrationEventHandler{TEvent}"/> registrados. Vive en el .Contracts del módulo que lo publica.
/// </summary>
public interface IIntegrationEvent
{
    Guid EventId { get; }

    DateTimeOffset OccurredAt { get; }
}

/// <summary>Consumidor de un evento de integración. Debe ser idempotente: la entrega es "al menos una vez".</summary>
public interface IIntegrationEventHandler<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task HandleAsync(TEvent integrationEvent, CancellationToken ct);
}
