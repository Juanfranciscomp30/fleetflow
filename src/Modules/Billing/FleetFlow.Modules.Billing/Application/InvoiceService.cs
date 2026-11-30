using FleetFlow.Modules.Billing.Contracts.Invoices;
using FleetFlow.Modules.Billing.Infrastructure.Pdf;
using FleetFlow.Modules.Billing.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Billing.Application;

/// <summary>Consultas de facturas y su PDF, siempre dentro de la empresa del contexto.</summary>
internal sealed class InvoiceService(BillingDbContext db)
{
    public async Task<IReadOnlyList<InvoiceSummaryDto>> ListAsync(int? year, int? month, CancellationToken ct)
    {
        var query = db.Invoices.AsNoTracking();
        if (year is not null)
        {
            query = query.Where(i => i.Year == year);
        }

        if (month is not null)
        {
            query = query.Where(i => i.Month == month);
        }

        return (await query
                .OrderByDescending(i => i.Year).ThenByDescending(i => i.Month).ThenByDescending(i => i.IssueYear).ThenByDescending(i => i.Sequence)
                .ToListAsync(ct))
            .Select(i => i.ToSummaryDto())
            .ToList();
    }

    public async Task<InvoiceDto?> GetAsync(Guid id, CancellationToken ct) =>
        (await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct))?.ToDto();

    public async Task<InvoiceDocument?> GetPdfAsync(Guid id, CancellationToken ct)
    {
        var invoice = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct);
        return invoice is null ? null : new InvoiceDocument($"factura-{invoice.Number}.pdf", InvoicePdfRenderer.Render(invoice));
    }
}
