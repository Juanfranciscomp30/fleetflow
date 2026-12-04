using FleetFlow.Modules.Billing.Domain;

namespace FleetFlow.Modules.Billing.UnitTests;

/// <summary>Spec 024 (CA-1): importes del presupuesto con redondeo por línea e IVA editable.</summary>
public sealed class QuoteCalculatorTests
{
    [Fact]
    public void CA1_calcula_base_iva_al_10_y_total_redondeando_cada_linea()
    {
        var result = QuoteCalculator.Calculate([("Autocar", 1m, 600m), ("Guía", 2m, 75.5m), ("Peaje", 3m, 0.335m)], 10m);

        Assert.Equal([600m, 151m, 1.01m], result.Lines.Select(l => l.Amount));
        Assert.Equal(752.01m, result.Subtotal);
        Assert.Equal(75.20m, result.VatAmount);
        Assert.Equal(827.21m, result.Total);
    }

    [Fact]
    public void CA1_el_iva_es_editable()
    {
        var result = QuoteCalculator.Calculate([("Autocar", 1m, 100m)], 21m);

        Assert.Equal((100m, 21m, 121m), (result.Subtotal, result.VatAmount, result.Total));
    }
}
