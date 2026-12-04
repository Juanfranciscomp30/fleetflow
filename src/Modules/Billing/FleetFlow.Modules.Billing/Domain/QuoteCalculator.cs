namespace FleetFlow.Modules.Billing.Domain;

/// <summary>Línea de presupuesto. <see cref="Amount"/> ya está redondeado a 2 decimales.</summary>
internal sealed record QuoteLine(string Concept, decimal Quantity, decimal UnitPrice, decimal Amount);

/// <summary>Importes de un presupuesto.</summary>
internal sealed record QuoteAmounts(IReadOnlyList<QuoteLine> Lines, decimal Subtotal, decimal VatAmount, decimal Total);

/// <summary>Cálculo puro de líneas, IVA (en porcentaje) y total de un presupuesto (spec 024). Redondeo por línea.</summary>
internal static class QuoteCalculator
{
    public static QuoteAmounts Calculate(IEnumerable<(string Concept, decimal Quantity, decimal UnitPrice)> lines, decimal vatRatePercent)
    {
        var calculated = lines
            .Select(l => new QuoteLine(l.Concept, l.Quantity, l.UnitPrice, Round(l.Quantity * l.UnitPrice)))
            .ToList();
        var subtotal = calculated.Sum(l => l.Amount);
        var vat = Round(subtotal * vatRatePercent / 100m);
        return new QuoteAmounts(calculated, subtotal, vat, subtotal + vat);
    }

    private static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
