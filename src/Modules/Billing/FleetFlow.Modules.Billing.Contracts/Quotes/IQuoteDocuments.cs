using FleetFlow.Modules.Billing.Contracts.Invoices;

namespace FleetFlow.Modules.Billing.Contracts.Quotes;

/// <summary>
/// PDF de un presupuesto enviado para otros módulos (Notifications lo adjunta al correo).
/// Recibe la empresa explícitamente porque se usa fuera de una petición HTTP.
/// </summary>
public interface IQuoteDocuments
{
    /// <summary>Null si el presupuesto no existe en esa empresa o aún no se ha enviado.</summary>
    Task<InvoiceDocument?> GetPdfAsync(Guid tenantId, Guid quoteId, CancellationToken cancellationToken = default);
}
