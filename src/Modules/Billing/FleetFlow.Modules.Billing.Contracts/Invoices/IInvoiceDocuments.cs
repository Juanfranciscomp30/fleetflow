namespace FleetFlow.Modules.Billing.Contracts.Invoices;

/// <summary>PDF de una factura listo para descargar o adjuntar.</summary>
public sealed record InvoiceDocument(string FileName, byte[] Content)
{
    public const string ContentType = "application/pdf";
}

/// <summary>
/// Consulta síncrona que Billing ofrece a otros módulos: el PDF de una factura de una empresa concreta.
/// Se usa fuera de una petición HTTP (por ejemplo, al procesar el Outbox), por eso recibe la empresa explícitamente.
/// </summary>
public interface IInvoiceDocuments
{
    /// <summary>Null si la factura no existe en esa empresa.</summary>
    Task<InvoiceDocument?> GetPdfAsync(Guid tenantId, Guid invoiceId, CancellationToken cancellationToken = default);
}
