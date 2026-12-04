namespace FleetFlow.Modules.Billing.Domain;

/// <summary>Línea de presupuesto. <see cref="Amount"/> ya está redondeado a 2 decimales.</summary>
internal sealed record QuoteLine(string Concept, decimal Quantity, decimal UnitPrice, decimal Amount);

/// <summary>Importes de un presupuesto.</summary>
internal sealed record QuoteAmounts(IReadOnlyList<QuoteLine> Lines, decimal Subtotal, decimal VatAmount, decimal Total);

/// <summary>Cálculo puro de líneas, IVA (en porcentaje) y total de un presupuesto (spec 024).</summary>
internal static class QuoteCalculator
{
    public static QuoteAmounts Calculate(IEnumerable<(string Concept, decimal Quantity, decimal UnitPrice)> lines, decimal vatRatePercent) =>
        throw new NotImplementedException();
}
