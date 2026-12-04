using FleetFlow.SharedKernel.Messaging;

namespace FleetFlow.Modules.Billing.Contracts.Quotes;

/// <summary>
/// Se publica (por el Outbox de Billing) cuando se envía un presupuesto. Notifications lo usa para mandar el correo con el PDF.
/// </summary>
public sealed record QuoteSentIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid TenantId,
    Guid QuoteId,
    string Number,
    string CustomerName,
    string CustomerEmail,
    decimal Total,
    DateOnly ValidUntil) : IIntegrationEvent;
