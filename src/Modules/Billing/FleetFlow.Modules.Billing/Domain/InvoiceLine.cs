namespace FleetFlow.Modules.Billing.Domain;

/// <summary>Línea de factura. <see cref="Amount"/> ya está redondeado a 2 decimales.</summary>
internal sealed record InvoiceLine(string Description, decimal Quantity, decimal UnitPrice, decimal Amount);
