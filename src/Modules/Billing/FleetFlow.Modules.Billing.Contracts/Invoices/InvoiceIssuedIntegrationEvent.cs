using FleetFlow.SharedKernel.Messaging;

namespace FleetFlow.Modules.Billing.Contracts.Invoices;

/// <summary>
/// Se publica (por el Outbox de Billing) cuando se emite una factura. Notifications lo usa para enviar el correo.
/// </summary>
public sealed record InvoiceIssuedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid TenantId,
    Guid InvoiceId,
    string Number,
    string CustomerName,
    string CustomerEmail,
    decimal Total) : IIntegrationEvent;
