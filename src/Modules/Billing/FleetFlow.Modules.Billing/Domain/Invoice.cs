using FleetFlow.SharedKernel.MultiTenancy;

namespace FleetFlow.Modules.Billing.Domain;

/// <summary>
/// Factura emitida. Inmutable: copia los datos del emisor y del cliente en el momento de emitirla,
/// así que el PDF se puede regenerar siempre igual aunque luego cambien el perfil o el cliente.
/// </summary>
internal sealed class Invoice : ITenantOwned
{
    private Invoice()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid CustomerId { get; private set; }

    public int Year { get; private set; }

    public int Month { get; private set; }

    /// <summary>Año de emisión: la numeración se reinicia cada año.</summary>
    public int IssueYear { get; private set; }

    /// <summary>Correlativo dentro de la empresa y el año de emisión.</summary>
    public int Sequence { get; private set; }

    /// <summary>AAAA-NNNN (S-3).</summary>
    public string Number { get; private set; } = null!;

    public DateTimeOffset IssuedAt { get; private set; }

    public string IssuerName { get; private set; } = null!;

    public string IssuerTaxId { get; private set; } = null!;

    public string IssuerAddress { get; private set; } = null!;

    public string? IssuerEmail { get; private set; }

    public string CustomerName { get; private set; } = null!;

    public string? CustomerTaxId { get; private set; }

    public string? CustomerAddress { get; private set; }

    public string CustomerEmail { get; private set; } = null!;

    public List<InvoiceLine> Lines { get; private set; } = [];

    public decimal Subtotal { get; private set; }

    public decimal VatRate { get; private set; }

    public decimal VatAmount { get; private set; }

    public decimal Total { get; private set; }

    /// <summary>Presupuesto del que sale la factura (spec 024); null en las mensuales.</summary>
    public Guid? QuoteId { get; private set; }

    public static string FormatNumber(int issueYear, int sequence) => $"{issueYear}-{sequence:D4}";

    public static Invoice Issue(
        BillingProfile issuer, Customer customer, int year, int month, int issueYear, int sequence, DateTimeOffset issuedAt, InvoiceAmounts amounts) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            TenantId = issuer.TenantId,
            CustomerId = customer.Id,
            Year = year,
            Month = month,
            IssueYear = issueYear,
            Sequence = sequence,
            Number = FormatNumber(issueYear, sequence),
            IssuedAt = issuedAt,
            IssuerName = issuer.LegalName,
            IssuerTaxId = issuer.TaxId,
            IssuerAddress = issuer.Address,
            IssuerEmail = issuer.Email,
            CustomerName = customer.Name,
            CustomerTaxId = customer.TaxId,
            CustomerAddress = customer.Address,
            CustomerEmail = customer.Email,
            Lines = amounts.Lines.ToList(),
            Subtotal = amounts.Subtotal,
            VatRate = InvoiceCalculator.VatRate,
            VatAmount = amounts.VatAmount,
            Total = amounts.Total,
        };

    /// <summary>
    /// Factura de un presupuesto aceptado (spec 024, CA-6): mismas líneas, IVA e importes; el periodo es el mes del servicio.
    /// Los datos del cliente son los actuales, como en las facturas mensuales.
    /// </summary>
    public static Invoice FromQuote(BillingProfile issuer, Customer customer, Quote quote, int issueYear, int sequence, DateTimeOffset issuedAt) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            TenantId = issuer.TenantId,
            CustomerId = quote.CustomerId,
            QuoteId = quote.Id,
            Year = quote.ServiceDate.Year,
            Month = quote.ServiceDate.Month,
            IssueYear = issueYear,
            Sequence = sequence,
            Number = FormatNumber(issueYear, sequence),
            IssuedAt = issuedAt,
            IssuerName = issuer.LegalName,
            IssuerTaxId = issuer.TaxId,
            IssuerAddress = issuer.Address,
            IssuerEmail = issuer.Email,
            CustomerName = customer.Name,
            CustomerTaxId = customer.TaxId,
            CustomerAddress = customer.Address,
            CustomerEmail = customer.Email,
            Lines = quote.Lines.Select(l => new InvoiceLine(l.Concept, l.Quantity, l.UnitPrice, l.Amount)).ToList(),
            Subtotal = quote.Subtotal,
            VatRate = quote.VatRate / 100m,
            VatAmount = quote.VatAmount,
            Total = quote.Total,
        };
}
