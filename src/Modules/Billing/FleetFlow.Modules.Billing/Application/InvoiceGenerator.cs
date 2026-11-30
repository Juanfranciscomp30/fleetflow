using FleetFlow.Modules.Billing.Contracts.Invoices;
using FleetFlow.Modules.Billing.Domain;
using FleetFlow.Modules.Billing.Infrastructure.Persistence;
using FleetFlow.SharedKernel.Messaging;

using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Billing.Application;

/// <summary>
/// Emite las facturas de un mes cerrado para la empresa del contexto (spec 004, CA-6 a CA-8).
/// Cada factura y su evento <see cref="InvoiceIssuedIntegrationEvent"/> se guardan en la misma transacción (Outbox).
/// </summary>
internal sealed class InvoiceGenerator(BillingDbContext db, TimeProvider timeProvider)
{
    public const int MaxMonthsBack = 12;

    public async Task<BillingResult<GenerateInvoicesResult>> GenerateAsync(int year, int month, CancellationToken ct)
    {
        var now = BillingClock.LocalNow(timeProvider);
        if (month is < 1 or > 12 || year < 2000)
        {
            return BillingResult<GenerateInvoicesResult>.Invalid("Month", "El periodo no es válido.");
        }

        var periodIndex = (year * 12) + month - 1;
        var currentIndex = (now.Year * 12) + now.Month - 1;
        if (periodIndex >= currentIndex)
        {
            return BillingResult<GenerateInvoicesResult>.Invalid("Month", "Solo se pueden facturar meses ya cerrados.");
        }

        // Las tarifas son las de hoy: facturar meses muy antiguos emitiría facturas (y correos) con precios que no tocaban.
        if (currentIndex - periodIndex > MaxMonthsBack)
        {
            return BillingResult<GenerateInvoicesResult>.Invalid("Month", $"Solo se pueden facturar los últimos {MaxMonthsBack} meses.");
        }

        var tenantId = db.CurrentTenantId ?? throw new InvalidOperationException("No hay empresa en el contexto.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Serializa las generaciones de una misma empresa (job y botón a la vez): numeración sin huecos ni duplicados.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({tenantId.ToString()}, 0))", ct);

        var issuer = await db.Profiles.AsNoTracking().FirstOrDefaultAsync(ct);
        if (issuer is null)
        {
            return BillingResult<GenerateInvoicesResult>.Conflict("La empresa no tiene datos fiscales de facturación.");
        }

        var customers = await db.Customers.AsNoTracking().OrderBy(c => c.NormalizedName).ToListAsync(ct);
        var alreadyInvoiced = (await db.Invoices
                .Where(i => i.Year == year && i.Month == month)
                .Select(i => i.CustomerId)
                .ToListAsync(ct))
            .ToHashSet();
        var sequence = await db.Invoices.Where(i => i.IssueYear == now.Year).MaxAsync(i => (int?)i.Sequence, ct) ?? 0;

        int created = 0, skipped = 0;
        foreach (var customer in customers)
        {
            var amounts = InvoiceCalculator.Calculate(customer.Tariffs, year, month);
            if (alreadyInvoiced.Contains(customer.Id) || amounts.Lines.Count == 0 || amounts.Total <= 0)
            {
                skipped++;
                continue;
            }

            var invoice = Invoice.Issue(issuer, customer, year, month, now.Year, ++sequence, timeProvider.GetUtcNow(), amounts);
            db.Invoices.Add(invoice);
            db.OutboxMessages.Add(OutboxMessage.From(new InvoiceIssuedIntegrationEvent(
                Guid.CreateVersion7(),
                invoice.IssuedAt,
                tenantId,
                invoice.Id,
                invoice.Number,
                invoice.CustomerName,
                invoice.CustomerEmail,
                invoice.Total)));
            created++;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return BillingResult<GenerateInvoicesResult>.Ok(new GenerateInvoicesResult(created, skipped));
    }
}
