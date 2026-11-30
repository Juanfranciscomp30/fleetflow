namespace FleetFlow.Modules.Billing.Domain;

/// <summary>Importes de una factura calculados a partir de las tarifas de un cliente.</summary>
internal sealed record InvoiceAmounts(IReadOnlyList<InvoiceLine> Lines, decimal Subtotal, decimal VatAmount, decimal Total);

/// <summary>Cálculo puro de líneas, IVA y total (spec 004, S-2).</summary>
internal static class InvoiceCalculator
{
    public const decimal VatRate = 0.10m;

    public static InvoiceAmounts Calculate(IEnumerable<Tariff> tariffs, int year, int month) =>
        throw new NotImplementedException();
}
