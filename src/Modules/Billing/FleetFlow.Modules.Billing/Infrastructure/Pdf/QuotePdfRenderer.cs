using System.Globalization;

using FleetFlow.Modules.Billing.Domain;

using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace FleetFlow.Modules.Billing.Infrastructure.Pdf;

/// <summary>
/// PDF de un presupuesto enviado (spec 024), con QuestPDF como las facturas. No se guarda: se regenera desde el
/// presupuesto, que ya no cambia una vez enviado.
/// </summary>
internal static class QuotePdfRenderer
{
    private static readonly NumberFormatInfo Spanish = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
    };

    static QuotePdfRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static byte[] Render(Quote quote) =>
        Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(x => x.FontSize(10));

            page.Header().Row(row =>
            {
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text(quote.IssuerName ?? string.Empty).FontSize(16).Bold();
                    col.Item().Text($"CIF: {quote.IssuerTaxId}");
                    col.Item().Text(quote.IssuerAddress ?? string.Empty);
                    if (quote.IssuerEmail is { } email)
                    {
                        col.Item().Text(email);
                    }
                });

                row.ConstantItem(200).AlignRight().Column(col =>
                {
                    col.Item().Text("PRESUPUESTO").FontSize(20).Bold().FontColor(Colors.Blue.Darken2);
                    col.Item().Text($"Nº {quote.Number}").Bold();
                    if (quote.SentAt is { } sentAt)
                    {
                        col.Item().Text($"Fecha: {Date(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(sentAt, Application.BillingClock.TimeZone).DateTime))}");
                    }

                    col.Item().Text($"Válido hasta: {Date(quote.ValidUntil)}");
                });
            });

            page.Content().PaddingVertical(20).Column(col =>
            {
                col.Spacing(15);

                col.Item().Background(Colors.Grey.Lighten4).Padding(10).Column(customer =>
                {
                    customer.Item().Text("Cliente").FontSize(8).FontColor(Colors.Grey.Darken1);
                    customer.Item().Text(quote.CustomerName).Bold();
                    if (quote.CustomerTaxId is { } taxId)
                    {
                        customer.Item().Text($"CIF: {taxId}");
                    }

                    if (quote.CustomerAddress is { } address)
                    {
                        customer.Item().Text(address);
                    }

                    if (quote.CustomerEmail is { } email)
                    {
                        customer.Item().Text(email);
                    }
                });

                col.Item().Column(service =>
                {
                    service.Item().Text("Servicio").Bold();
                    service.Item().Text($"Fecha: {Date(quote.ServiceDate)}");
                    service.Item().Text($"Trayecto: {quote.Origin} → {quote.Destination}");
                    service.Item().Text($"Pasajeros: {quote.Passengers}");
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

                    foreach (var line in quote.Lines)
                    {
                        BodyCell(table.Cell()).Text(line.Concept);
                        BodyCell(table.Cell()).AlignRight().Text(line.Quantity.ToString("0.##", Spanish));
                        BodyCell(table.Cell()).AlignRight().Text(Money(line.UnitPrice));
                        BodyCell(table.Cell()).AlignRight().Text(Money(line.Amount));
                    }
                });

                col.Item().AlignRight().Width(220).Column(totals =>
                {
                    TotalRow(totals, "Base imponible", quote.Subtotal);
                    TotalRow(totals, $"IVA {quote.VatRate.ToString("0.##", Spanish)} %", quote.VatAmount);
                    totals.Item().PaddingTop(5).BorderTop(1).Row(row =>
                    {
                        row.RelativeItem().Text("Total").Bold().FontSize(12);
                        row.RelativeItem().AlignRight().Text(Money(quote.Total)).Bold().FontSize(12);
                    });
                });
            });

            page.Footer().AlignCenter().Text(text =>
            {
                text.Span("Generado con FleetFlow · Página ").FontSize(8).FontColor(Colors.Grey.Darken1);
                text.CurrentPageNumber().FontSize(8).FontColor(Colors.Grey.Darken1);
            });
        })).GeneratePdf();

    private static string Date(DateOnly date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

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
