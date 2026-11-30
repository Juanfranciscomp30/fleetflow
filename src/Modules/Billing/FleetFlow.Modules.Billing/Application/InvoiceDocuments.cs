using FleetFlow.Modules.Billing.Contracts.Invoices;
using FleetFlow.Modules.Billing.Infrastructure.Persistence;

namespace FleetFlow.Modules.Billing.Application;

/// <summary>
/// Implementación de <see cref="IInvoiceDocuments"/> para otros módulos (Notifications adjunta el PDF al correo).
/// Fija la empresa a mano porque se llama fuera de una petición HTTP.
/// </summary>
internal sealed class InvoiceDocuments(BillingDbContext db, InvoiceService invoices) : IInvoiceDocuments
{
    public Task<InvoiceDocument?> GetPdfAsync(Guid tenantId, Guid invoiceId, CancellationToken cancellationToken = default)
    {
        db.UseTenant(tenantId);
        return invoices.GetPdfAsync(invoiceId, cancellationToken);
    }
}
