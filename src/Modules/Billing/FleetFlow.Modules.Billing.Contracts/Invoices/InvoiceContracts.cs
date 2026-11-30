namespace FleetFlow.Modules.Billing.Contracts.Invoices;

/// <summary>Mes cerrado que se quiere facturar.</summary>
public sealed record GenerateInvoicesRequest(int Year, int Month);

/// <summary>Resultado de una generación: facturas creadas y clientes que no la necesitaban (ya facturados o sin importe).</summary>
public sealed record GenerateInvoicesResult(int Created, int Skipped);

public sealed record InvoiceLineDto(string Description, decimal Quantity, decimal UnitPrice, decimal Amount);

/// <summary>Datos de una de las partes (emisor o cliente) copiados en la factura al emitirla.</summary>
public sealed record InvoicePartyDto(string Name, string? TaxId, string? Address, string? Email);

/// <summary>Fila del listado de facturas.</summary>
public sealed record InvoiceSummaryDto(
    Guid Id, string Number, int Year, int Month, Guid CustomerId, string CustomerName, decimal Total, DateTimeOffset IssuedAt);

/// <summary>Factura completa con sus líneas.</summary>
public sealed record InvoiceDto(
    Guid Id,
    string Number,
    int Year,
    int Month,
    DateTimeOffset IssuedAt,
    Guid CustomerId,
    InvoicePartyDto Issuer,
    InvoicePartyDto Customer,
    IReadOnlyList<InvoiceLineDto> Lines,
    decimal Subtotal,
    decimal VatRate,
    decimal VatAmount,
    decimal Total);
