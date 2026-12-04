using FleetFlow.Modules.Billing.Contracts.Invoices;
using FleetFlow.Modules.Billing.Contracts.Quotes;
using FleetFlow.Modules.Billing.Domain;
using FleetFlow.Modules.Billing.Infrastructure.Pdf;
using FleetFlow.Modules.Billing.Infrastructure.Persistence;
using FleetFlow.SharedKernel.Messaging;

using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Billing.Application;

/// <summary>Casos de uso de los presupuestos (spec 024), siempre dentro de la empresa del contexto.</summary>
internal sealed class QuoteService(BillingDbContext db, TimeProvider timeProvider)
{
    /// <summary>Validez por defecto de un presupuesto.</summary>
    public const int DefaultValidityDays = 30;

    /// <summary>IVA por defecto: transporte de viajeros.</summary>
    public const decimal DefaultVatRate = 10m;

    private const string ConcurrentChange = "El presupuesto ha cambiado mientras tanto: recarga y vuelve a intentarlo.";

    private DateOnly Today => DateOnly.FromDateTime(BillingClock.LocalNow(timeProvider).DateTime);

    public async Task<IReadOnlyList<QuoteDto>> ListAsync(QuoteStatus? status, CancellationToken ct)
    {
        var today = Today;
        var query = db.Quotes.AsNoTracking();
        query = status switch
        {
            null => query,
            QuoteStatus.Expired => query.Where(q => q.Status == QuoteStatus.Sent && q.ValidUntil < today),
            QuoteStatus.Sent => query.Where(q => q.Status == QuoteStatus.Sent && q.ValidUntil >= today),
            _ => query.Where(q => q.Status == status),
        };

        return (await query.OrderByDescending(q => q.CreatedAt).ToListAsync(ct))
            .Select(q => q.ToDto(today))
            .ToList();
    }

    public async Task<QuoteDto?> GetAsync(Guid id, CancellationToken ct) =>
        (await db.Quotes.AsNoTracking().FirstOrDefaultAsync(q => q.Id == id, ct))?.ToDto(Today);

    public async Task<BillingResult<QuoteDto>> CreateAsync(SaveQuoteRequest request, CancellationToken ct)
    {
        var (data, customer, errors) = await ValidateAsync(request, ct);
        if (errors is not null)
        {
            return BillingResult<QuoteDto>.Invalid(errors);
        }

        var tenantId = db.CurrentTenantId ?? throw new InvalidOperationException("No hay empresa en el contexto.");
        var quote = Quote.Create(tenantId, customer!, data!, timeProvider.GetUtcNow());
        db.Quotes.Add(quote);
        await db.SaveChangesAsync(ct);
        return BillingResult<QuoteDto>.Ok(quote.ToDto(Today));
    }

    public async Task<BillingResult<QuoteDto>> UpdateAsync(Guid id, SaveQuoteRequest request, CancellationToken ct)
    {
        var quote = await db.Quotes.FirstOrDefaultAsync(q => q.Id == id, ct);
        if (quote is null)
        {
            return BillingResult<QuoteDto>.NotFound();
        }

        if (quote.Status != QuoteStatus.Draft)
        {
            return BillingResult<QuoteDto>.Conflict("Solo se puede editar un presupuesto en borrador.");
        }

        var (data, customer, errors) = await ValidateAsync(request, ct);
        if (errors is not null)
        {
            return BillingResult<QuoteDto>.Invalid(errors);
        }

        quote.Update(customer!, data!);
        if (!await TrySaveAsync(ct))
        {
            return BillingResult<QuoteDto>.Conflict(ConcurrentChange);
        }

        return BillingResult<QuoteDto>.Ok(quote.ToDto(Today));
    }

    /// <summary>Numera el presupuesto, copia emisor y cliente y deja el correo con el PDF en el Outbox (CA-3, CA-7).</summary>
    public async Task<BillingResult<QuoteDto>> SendAsync(Guid id, CancellationToken ct)
    {
        var tenantId = db.CurrentTenantId ?? throw new InvalidOperationException("No hay empresa en el contexto.");
        var today = Today;
        var now = timeProvider.GetUtcNow();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.LockQuoteSeriesAsync(tenantId, ct);

        var quote = await db.Quotes.FirstOrDefaultAsync(q => q.Id == id, ct);
        if (quote is null)
        {
            return BillingResult<QuoteDto>.NotFound();
        }

        if (quote.Status != QuoteStatus.Draft)
        {
            return BillingResult<QuoteDto>.Conflict("El presupuesto ya se ha enviado.");
        }

        if (quote.ValidUntil < today)
        {
            return BillingResult<QuoteDto>.Conflict("La validez del presupuesto ya ha pasado: cámbiala antes de enviarlo.");
        }

        var issuer = await db.Profiles.AsNoTracking().FirstOrDefaultAsync(ct);
        if (issuer is null)
        {
            return BillingResult<QuoteDto>.Conflict("La empresa no tiene datos fiscales de facturación.");
        }

        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == quote.CustomerId, ct);
        if (customer is null)
        {
            return BillingResult<QuoteDto>.Conflict("El cliente del presupuesto ya no existe.");
        }

        var year = today.Year;
        var sequence = (await db.Quotes.Where(q => q.NumberYear == year).MaxAsync(q => q.Sequence, ct) ?? 0) + 1;
        quote.Send(issuer, customer, year, sequence, now);
        db.OutboxMessages.Add(OutboxMessage.From(new QuoteSentIntegrationEvent(
            Guid.CreateVersion7(),
            now,
            tenantId,
            quote.Id,
            quote.Number!,
            quote.CustomerName,
            quote.CustomerEmail!,
            quote.Total,
            quote.ValidUntil)));

        if (!await TrySaveAsync(ct))
        {
            return BillingResult<QuoteDto>.Conflict(ConcurrentChange);
        }

        await transaction.CommitAsync(ct);
        return BillingResult<QuoteDto>.Ok(quote.ToDto(today));
    }

    /// <summary>Anota la respuesta del cliente (CA-4, CA-5).</summary>
    public async Task<BillingResult<QuoteDto>> ChangeStatusAsync(Guid id, ChangeQuoteStatusRequest request, CancellationToken ct)
    {
        var quote = await db.Quotes.FirstOrDefaultAsync(q => q.Id == id, ct);
        if (quote is null)
        {
            return BillingResult<QuoteDto>.NotFound();
        }

        if (request.Status is not (QuoteStatus.Accepted or QuoteStatus.Rejected))
        {
            return BillingResult<QuoteDto>.Invalid(nameof(request.Status), "El estado debe ser Accepted o Rejected.");
        }

        var today = Today;
        try
        {
            quote.Answer(request.Status.Value, today);
        }
        catch (QuoteStateException e)
        {
            return BillingResult<QuoteDto>.Conflict(
                e.Current == QuoteStatus.Expired ? "El presupuesto ha caducado." : "Solo se puede aceptar o rechazar un presupuesto enviado.");
        }

        if (!await TrySaveAsync(ct))
        {
            return BillingResult<QuoteDto>.Conflict(ConcurrentChange);
        }

        return BillingResult<QuoteDto>.Ok(quote.ToDto(today));
    }

    /// <summary>
    /// Convierte un presupuesto aceptado en factura con el siguiente número de la serie de facturas (CA-6).
    /// La factura sigue el camino de la spec 004: Outbox, correo con el PDF y numeración sin huecos.
    /// </summary>
    public async Task<BillingResult<QuoteInvoicedResult>> InvoiceAsync(Guid id, CancellationToken ct)
    {
        var tenantId = db.CurrentTenantId ?? throw new InvalidOperationException("No hay empresa en el contexto.");
        var now = timeProvider.GetUtcNow();
        var issueYear = BillingClock.LocalNow(timeProvider).Year;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Mismo bloqueo que la generación mensual: comparten la serie de facturas.
        await db.LockInvoiceSeriesAsync(tenantId, ct);

        var quote = await db.Quotes.FirstOrDefaultAsync(q => q.Id == id, ct);
        if (quote is null)
        {
            return BillingResult<QuoteInvoicedResult>.NotFound();
        }

        if (quote.Status != QuoteStatus.Accepted)
        {
            return BillingResult<QuoteInvoicedResult>.Conflict(
                quote.Status == QuoteStatus.Invoiced ? "El presupuesto ya está facturado." : "Solo se factura un presupuesto aceptado.");
        }

        var issuer = await db.Profiles.AsNoTracking().FirstOrDefaultAsync(ct);
        if (issuer is null)
        {
            return BillingResult<QuoteInvoicedResult>.Conflict("La empresa no tiene datos fiscales de facturación.");
        }

        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == quote.CustomerId, ct);
        if (customer is null)
        {
            return BillingResult<QuoteInvoicedResult>.Conflict("El cliente del presupuesto ya no existe.");
        }

        var sequence = (await db.Invoices.Where(i => i.IssueYear == issueYear).MaxAsync(i => (int?)i.Sequence, ct) ?? 0) + 1;
        var invoice = Invoice.FromQuote(issuer, customer, quote, issueYear, sequence, now);
        db.Invoices.Add(invoice);
        quote.MarkInvoiced(invoice.Id);
        db.OutboxMessages.Add(OutboxMessage.From(new InvoiceIssuedIntegrationEvent(
            Guid.CreateVersion7(),
            now,
            tenantId,
            invoice.Id,
            invoice.Number,
            invoice.CustomerName,
            invoice.CustomerEmail,
            invoice.Total)));

        if (!await TrySaveAsync(ct))
        {
            return BillingResult<QuoteInvoicedResult>.Conflict(ConcurrentChange);
        }

        await transaction.CommitAsync(ct);
        return BillingResult<QuoteInvoicedResult>.Ok(new QuoteInvoicedResult(invoice.Id, invoice.Number));
    }

    /// <summary>PDF del presupuesto: solo existe una vez enviado (con número y datos fijados).</summary>
    public async Task<BillingResult<InvoiceDocument>> GetPdfAsync(Guid id, CancellationToken ct)
    {
        var quote = await db.Quotes.AsNoTracking().FirstOrDefaultAsync(q => q.Id == id, ct);
        if (quote is null)
        {
            return BillingResult<InvoiceDocument>.NotFound();
        }

        return quote.Number is null
            ? BillingResult<InvoiceDocument>.Conflict("El PDF se genera al enviar el presupuesto.")
            : BillingResult<InvoiceDocument>.Ok(new InvoiceDocument($"presupuesto-{quote.Number}.pdf", QuotePdfRenderer.Render(quote)));
    }

    /// <summary>Guarda; false si otra petición cambió el presupuesto entre la lectura y la escritura (xmin).</summary>
    private async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    private async Task<(QuoteData? Data, Customer? Customer, Dictionary<string, string[]>? Errors)> ValidateAsync(
        SaveQuoteRequest request, CancellationToken ct)
    {
        var today = Today;
        var errors = BillingValidator.Validate(request, today);
        Customer? customer = null;
        if (!errors.ContainsKey(nameof(request.CustomerId)))
        {
            // El filtro por empresa hace que un cliente de otra empresa "no exista".
            customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.CustomerId, ct);
            if (customer is null)
            {
                errors[nameof(request.CustomerId)] = ["El cliente no existe."];
            }
        }

        if (errors.Count > 0)
        {
            return (null, null, errors);
        }

        var data = new QuoteData(
            request.ServiceDate!.Value,
            request.Origin!,
            request.Destination!,
            request.Passengers,
            request.Lines!.Select(l => (l.Concept!, l.Quantity, l.UnitPrice)).ToList(),
            request.VatRate ?? DefaultVatRate,
            request.ValidUntil ?? today.AddDays(DefaultValidityDays));
        return (data, customer, null);
    }
}

/// <summary>Implementación de <see cref="IQuoteDocuments"/> para Notifications (fuera de una petición HTTP).</summary>
internal sealed class QuoteDocuments(BillingDbContext db, QuoteService quotes) : IQuoteDocuments
{
    public async Task<InvoiceDocument?> GetPdfAsync(Guid tenantId, Guid quoteId, CancellationToken cancellationToken = default)
    {
        db.UseTenant(tenantId);
        var result = await quotes.GetPdfAsync(quoteId, cancellationToken);
        return result.Failure == BillingFailure.None ? result.Value : null;
    }
}
