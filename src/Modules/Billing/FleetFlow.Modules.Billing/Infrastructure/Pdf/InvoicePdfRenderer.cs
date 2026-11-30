using System.Globalization;

using FleetFlow.Modules.Billing.Domain;

using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace FleetFlow.Modules.Billing.Infrastructure.Pdf;

/// <summary>
/// Genera el PDF de una factura con QuestPDF (licencia Community, spec 004 S-6).
/// No se guarda: se regenera desde la factura, que es inmutable.
/// </summary>
internal static class InvoicePdfRenderer
{
    // La API corre con InvariantGlobalization (sin culturas): formato español a mano.
    private static readonly NumberFormatInfo Spanish = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
    };

    static InvoicePdfRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static byte[] Render(Invoice invoice) =>
        Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(x => x.FontSize(10));

            page.Header().Row(row =>
            {
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text(invoice.IssuerName).FontSize(16).Bold();
                    col.Item().Text($"CIF: {invoice.IssuerTaxId}");
                    col.Item().Text(invoice.IssuerAddress);
                    if (invoice.IssuerEmail is { } email)
                    {
                        col.Item().Text(email);
                    }
                });

                row.ConstantItem(180).AlignRight().Column(col =>
                {
                    col.Item().Text("FACTURA").FontSize(20).Bold().FontColor(Colors.Blue.Darken2);
                    col.Item().Text($"Nº {invoice.Number}").Bold();
                    col.Item().Text($"Fecha: {TimeZoneInfo.ConvertTime(invoice.IssuedAt, Application.BillingClock.TimeZone).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}");
                    col.Item().Text($"Periodo: {invoice.Month:D2}/{invoice.Year}");
                });
            });

            page.Content().PaddingVertical(20).Column(col =>
            {
                col.Spacing(15);

                col.Item().Background(Colors.Grey.Lighten4).Padding(10).Column(customer =>
                {
                    customer.Item().Text("Facturar a").FontSize(8).FontColor(Colors.Grey.Darken1);
                    customer.Item().Text(invoice.CustomerName).Bold();
                    if (invoice.CustomerTaxId is { } taxId)
                    {
                        customer.Item().Text($"CIF: {taxId}");
                    }

                    if (invoice.CustomerAddress is { } address)
                    {
                        customer.Item().Text(address);
                    }

                    customer.Item().Text(invoice.CustomerEmail);
                });

                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(5);
                        columns.RelativeColumn(1);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(2);
                    });

                    table.Header(header =>
                    {
                        HeaderCell(header.Cell(), "Concepto");
                        HeaderCell(header.Cell(), "Cant.", right: true);
                        HeaderCell(header.Cell(), "Precio", right: true);
                        HeaderCell(header.Cell(), "Importe", right: true);
                    });

                    foreach (var line in invoice.Lines)
                    {
                        BodyCell(table.Cell()).Text(line.Description);
                        BodyCell(table.Cell()).AlignRight().Text(line.Quantity.ToString("0.##", Spanish));
                        BodyCell(table.Cell()).AlignRight().Text(Money(line.UnitPrice));
                        BodyCell(table.Cell()).AlignRight().Text(Money(line.Amount));
                    }
                });

                col.Item().AlignRight().Width(220).Column(totals =>
                {
                    TotalRow(totals, "Base imponible", invoice.Subtotal);
                    TotalRow(totals, $"IVA {invoice.VatRate * 100:0.##} %", invoice.VatAmount);
                    totals.Item().PaddingTop(5).BorderTop(1).Row(row =>
                    {
                        row.RelativeItem().Text("Total").Bold().FontSize(12);
                        row.RelativeItem().AlignRight().Text(Money(invoice.Total)).Bold().FontSize(12);
                    });
                });
            });

            page.Footer().AlignCenter().Text(text =>
            {
                text.Span("Generada con FleetFlow · Página ").FontSize(8).FontColor(Colors.Grey.Darken1);
                text.CurrentPageNumber().FontSize(8).FontColor(Colors.Grey.Darken1);
            });
        })).GeneratePdf();

    private static string Money(decimal amount) => $"{amount.ToString("#,##0.00", Spanish)} €";

    private static void HeaderCell(IContainer cell, string text, bool right = false)
    {
        var container = cell.BorderBottom(1).PaddingVertical(4);
        (right ? container.AlignRight() : container).Text(text).Bold();
    }

    private static IContainer BodyCell(IContainer cell) => cell.BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(4);

    private static void TotalRow(ColumnDescriptor column, string label, decimal amount) =>
        column.Item().Row(row =>
        {
            row.RelativeItem().Text(label);
            row.RelativeItem().AlignRight().Text(Money(amount));
        });
}
