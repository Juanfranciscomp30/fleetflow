using FleetFlow.Modules.Billing.Contracts.Quotes;
using FleetFlow.SharedKernel.MultiTenancy;

namespace FleetFlow.Modules.Billing.Domain;

/// <summary>
/// Presupuesto de un servicio discrecional (spec 024): <c>Draft</c> → <c>Sent</c> → <c>Accepted</c> | <c>Rejected</c>;
/// <c>Accepted</c> → <c>Invoiced</c>. <c>Expired</c> no se guarda: un <c>Sent</c> cuya validez ya pasó se ve caducado.
/// Al enviarlo se numera y se copian los datos del emisor y del cliente, así que el PDF ya no cambia.
/// </summary>
internal sealed class Quote : ITenantOwned
{
    private Quote()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid CustomerId { get; private set; }

    public string CustomerName { get; private set; } = null!;

    /// <summary>Año de envío: la numeración se reinicia cada año.</summary>
    public int? NumberYear { get; private set; }

    public int? Sequence { get; private set; }

    /// <summary>P-AAAA-NNNN, al enviarlo.</summary>
    public string? Number { get; private set; }

    public DateOnly ServiceDate { get; private set; }

    public string Origin { get; private set; } = null!;

    public string Destination { get; private set; } = null!;

    public int Passengers { get; private set; }

    public List<QuoteLine> Lines { get; private set; } = [];

    /// <summary>IVA en porcentaje (10 = 10 %).</summary>
    public decimal VatRate { get; private set; }

    public decimal Subtotal { get; private set; }

    public decimal VatAmount { get; private set; }

    public decimal Total { get; private set; }

    public DateOnly ValidUntil { get; private set; }

    /// <summary>Estado guardado; nunca <c>Expired</c> (ver <see cref="StatusOn"/>).</summary>
    public QuoteStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public string? IssuerName { get; private set; }

    public string? IssuerTaxId { get; private set; }

    public string? IssuerAddress { get; private set; }

    public string? IssuerEmail { get; private set; }

    public string? CustomerTaxId { get; private set; }

    public string? CustomerAddress { get; private set; }

    public string? CustomerEmail { get; private set; }

    public Guid? InvoiceId { get; private set; }

    /// <summary>Token de concurrencia (xmin de PostgreSQL): dos cambios a la vez no se pisan, el segundo da 409.</summary>
    public uint Version { get; private set; }

    public static string FormatNumber(int year, int sequence) => $"P-{year}-{sequence:D4}";

    public static Quote Create(Guid tenantId, Customer customer, QuoteData data, DateTimeOffset now)
    {
        var quote = new Quote { Id = Guid.CreateVersion7(), TenantId = tenantId, Status = QuoteStatus.Draft, CreatedAt = now };
        quote.Update(customer, data);
        return quote;
    }

    /// <summary>Estado visible hoy: un enviado con la validez vencida está caducado (CA-5).</summary>
    public QuoteStatus StatusOn(DateOnly today) =>
        Status == QuoteStatus.Sent && ValidUntil < today ? QuoteStatus.Expired : Status;

    public void Update(Customer customer, QuoteData data)
    {
        EnsureStatus(QuoteStatus.Draft);
        var amounts = QuoteCalculator.Calculate(data.Lines.Select(l => (l.Concept.Trim(), l.Quantity, l.UnitPrice)), data.VatRate);
        CustomerId = customer.Id;
        CustomerName = customer.Name;
        ServiceDate = data.ServiceDate;
        Origin = data.Origin.Trim();
        Destination = data.Destination.Trim();
        Passengers = data.Passengers;
        Lines = amounts.Lines.ToList();
        VatRate = data.VatRate;
        Subtotal = amounts.Subtotal;
        VatAmount = amounts.VatAmount;
        Total = amounts.Total;
        ValidUntil = data.ValidUntil;
    }

    public void Send(BillingProfile issuer, Customer customer, int year, int sequence, DateTimeOffset now)
    {
        EnsureStatus(QuoteStatus.Draft);
        NumberYear = year;
        Sequence = sequence;
        Number = FormatNumber(year, sequence);
        SentAt = now;
        Status = QuoteStatus.Sent;
        IssuerName = issuer.LegalName;
        IssuerTaxId = issuer.TaxId;
        IssuerAddress = issuer.Address;
        IssuerEmail = issuer.Email;
        CustomerName = customer.Name;
        CustomerTaxId = customer.TaxId;
        CustomerAddress = customer.Address;
        CustomerEmail = customer.Email;
    }

    /// <summary>La oficina anota la respuesta del cliente: solo desde un enviado que no ha caducado (CA-4, CA-5).</summary>
    public void Answer(QuoteStatus answer, DateOnly today)
    {
        if (answer is not (QuoteStatus.Accepted or QuoteStatus.Rejected))
        {
            throw new ArgumentOutOfRangeException(nameof(answer), answer, "Solo se puede aceptar o rechazar.");
        }

        if (StatusOn(today) != QuoteStatus.Sent)
        {
            throw new QuoteStateException(StatusOn(today));
        }

        Status = answer;
    }

    public void MarkInvoiced(Guid invoiceId)
    {
        EnsureStatus(QuoteStatus.Accepted);
        InvoiceId = invoiceId;
        Status = QuoteStatus.Invoiced;
    }

    private void EnsureStatus(QuoteStatus expected)
    {
        if (Status != expected)
        {
            throw new QuoteStateException(Status);
        }
    }
}

/// <summary>Datos editables de un presupuesto, ya validados.</summary>
internal sealed record QuoteData(
    DateOnly ServiceDate,
    string Origin,
    string Destination,
    int Passengers,
    IReadOnlyList<(string Concept, decimal Quantity, decimal UnitPrice)> Lines,
    decimal VatRate,
    DateOnly ValidUntil);

/// <summary>La operación no se permite en el estado actual del presupuesto (409).</summary>
internal sealed class QuoteStateException(QuoteStatus current)
    : InvalidOperationException($"No se puede hacer en un presupuesto en estado {current}.")
{
    public QuoteStatus Current { get; } = current;
}
