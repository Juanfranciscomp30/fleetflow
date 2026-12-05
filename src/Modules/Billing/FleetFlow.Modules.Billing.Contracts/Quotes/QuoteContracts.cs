using System.Text.Json.Serialization;

namespace FleetFlow.Modules.Billing.Contracts.Quotes;

/// <summary>Estado de un presupuesto (spec 024). Se serializa por nombre (<c>"Draft"</c>...).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<QuoteStatus>))]
public enum QuoteStatus
{
    Draft,
    Sent,
    Accepted,
    Rejected,
    Expired,
    Invoiced,
}

/// <summary>Línea de un presupuesto tal como la escribe la oficina.</summary>
public sealed record QuoteLineRequest(string? Concept, decimal Quantity, decimal UnitPrice);

/// <summary>
/// Alta o edición de un presupuesto. <c>VatRate</c> en porcentaje (0-21, por defecto 10) y <c>ValidUntil</c>
/// opcional (por defecto, 30 días desde hoy).
/// </summary>
public sealed record SaveQuoteRequest(
    Guid? CustomerId,
    DateOnly? ServiceDate,
    string? Origin,
    string? Destination,
    int Passengers,
    IReadOnlyList<QuoteLineRequest>? Lines,
    decimal? VatRate = null,
    DateOnly? ValidUntil = null);

/// <summary>Cambio de estado manual cuando el cliente contesta: solo <c>Accepted</c> o <c>Rejected</c>.</summary>
public sealed record ChangeQuoteStatusRequest(QuoteStatus? Status);

/// <summary>Línea con su importe ya redondeado a 2 decimales.</summary>
public sealed record QuoteLineDto(string Concept, decimal Quantity, decimal UnitPrice, decimal Amount);

/// <summary>Presupuesto completo con importes calculados. <c>Number</c> es null hasta que se envía.</summary>
public sealed record QuoteDto(
    Guid Id,
    string? Number,
    QuoteStatus Status,
    Guid CustomerId,
    string CustomerName,
    DateOnly ServiceDate,
    string Origin,
    string Destination,
    int Passengers,
    IReadOnlyList<QuoteLineDto> Lines,
    decimal VatRate,
    decimal Subtotal,
    decimal VatAmount,
    decimal Total,
    DateOnly ValidUntil,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt,
    Guid? InvoiceId);

/// <summary>Factura creada al convertir un presupuesto aceptado.</summary>
public sealed record QuoteInvoicedResult(Guid InvoiceId, string Number);
