using FleetFlow.Modules.Billing.Domain;

namespace FleetFlow.Modules.Billing.UnitTests;

/// <summary>Spec 004 (CA-6, S-2): cálculo de líneas, IVA del 10 % y redondeo por línea.</summary>
public sealed class InvoiceCalculatorTests
{
    [Fact]
    public void CA6_cuota_mensual_y_pasajeros_generan_dos_lineas_con_iva_del_10()
    {
        var result = InvoiceCalculator.Calculate([new Tariff("Ruta 1", null, 1000m, 15m, 20)], 2026, 10);

        Assert.Equal(
            [
                new InvoiceLine("Ruta 1 · cuota mensual 10/2026", 1m, 1000m, 1000m),
                new InvoiceLine("Ruta 1 · pasajeros", 20m, 15m, 300m),
            ],
            result.Lines);
        Assert.Equal(1300m, result.Subtotal);
        Assert.Equal(130m, result.VatAmount);
        Assert.Equal(1430m, result.Total);
    }

    [Fact]
    public void CA6_redondea_cada_linea_y_el_iva_a_dos_decimales_alejandose_de_cero()
    {
        var result = InvoiceCalculator.Calculate([new Tariff("Ruta 1", null, 1000.005m, 0.333m, 3)], 2026, 1);

        Assert.Equal([1000.01m, 1.00m], result.Lines.Select(l => l.Amount));
        Assert.Equal(1001.01m, result.Subtotal);
        Assert.Equal(100.10m, result.VatAmount);
        Assert.Equal(1101.11m, result.Total);
    }

    [Theory]
    [InlineData(0, 15, 20, 1)] // solo pasajeros
    [InlineData(500, 0, 20, 1)] // precio por pasajero a 0: solo cuota
    [InlineData(500, 15, 0, 1)] // sin pasajeros: solo cuota
    public void CA6_solo_se_generan_lineas_con_importe(decimal fee, decimal price, int passengers, int expectedLines)
    {
        var result = InvoiceCalculator.Calculate([new Tariff("Ruta 1", null, fee, price, passengers)], 2026, 10);

        Assert.Equal(expectedLines, result.Lines.Count);
    }

    [Fact]
    public void CA7_un_cliente_sin_tarifas_no_tiene_nada_que_facturar()
    {
        var result = InvoiceCalculator.Calculate([], 2026, 10);

        Assert.Empty(result.Lines);
        Assert.Equal(0m, result.Total);
    }
}
