namespace FleetFlow.SharedKernel.Messaging;

/// <summary>Evento que un módulo publica para otros módulos. Viaja por el Outbox del módulo que lo emite.</summary>
public interface IIntegrationEvent
{
    Guid Id { get; }

    DateTimeOffset OccurredAt { get; }
}

/// <summary>Manejador de un evento de integración. Se registra en DI en el módulo que lo consume.</summary>
public interface IIntegrationEventHandler<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken);
}
