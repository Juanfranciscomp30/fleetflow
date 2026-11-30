namespace FleetFlow.Modules.Billing.Domain;

/// <summary>Importes de una factura calculados a partir de las tarifas de un cliente.</summary>
internal sealed record InvoiceAmounts(IReadOnlyList<InvoiceLine> Lines, decimal Subtotal, decimal VatAmount, decimal Total);

/// <summary>Cálculo puro de líneas, IVA y total (spec 004, S-1 y S-2).</summary>
internal static class InvoiceCalculator
{
    /// <summary>IVA del transporte de viajeros en España (S-2).</summary>
    public const decimal VatRate = 0.10m;

    public static InvoiceAmounts Calculate(IEnumerable<Tariff> tariffs, int year, int month)
    {
        var lines = new List<InvoiceLine>();
        foreach (var tariff in tariffs)
        {
            if (tariff.MonthlyFee > 0)
            {
                lines.Add(Line($"{tariff.Description} · cuota mensual {month}/{year}", 1, tariff.MonthlyFee));
            }

            if (tariff.Passengers > 0 && tariff.PricePerPassenger > 0)
            {
                lines.Add(Line($"{tariff.Description} · pasajeros", tariff.Passengers, tariff.PricePerPassenger));
            }
        }

        var subtotal = lines.Sum(l => l.Amount);
        var vat = Round(subtotal * VatRate);
        return new InvoiceAmounts(lines, subtotal, vat, subtotal + vat);
    }

    private static InvoiceLine Line(string description, decimal quantity, decimal unitPrice) =>
        new(description, quantity, unitPrice, Round(quantity * unitPrice));

    private static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
