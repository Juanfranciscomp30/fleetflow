using System.Globalization;
using FleetFlow.Modules.Billing.Contracts.Invoices;
using FleetFlow.Modules.Notifications.Email;
using FleetFlow.SharedKernel.Messaging;

namespace FleetFlow.Modules.Notifications.Billing;

/// <summary>
/// Envía la factura recién emitida al cliente con el PDF adjunto (spec 004, CA-12).
/// Llega por el Outbox de Billing; el PDF se pide a Billing por su contrato <see cref="IInvoiceDocuments"/>.
/// </summary>
internal sealed class InvoiceIssuedEmailHandler(IInvoiceDocuments documents, IEmailSender sender)
    : IIntegrationEventHandler<InvoiceIssuedIntegrationEvent>
{
    public async Task HandleAsync(InvoiceIssuedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        var pdf = await documents.GetPdfAsync(integrationEvent.TenantId, integrationEvent.InvoiceId, cancellationToken)
            ?? throw new InvalidOperationException($"La factura {integrationEvent.InvoiceId} no existe.");

        var total = integrationEvent.Total.ToString("#,##0.00", new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "." });
        var body = $"""
            Hola, {integrationEvent.CustomerName}:

            Te enviamos adjunta la factura {integrationEvent.Number} por un importe total de {total} €.

            Un saludo.
            """;

        await sender.SendAsync(
            new EmailMessage(
                integrationEvent.CustomerEmail,
                $"Factura {integrationEvent.Number}",
                body,
                [new EmailAttachment(pdf.FileName, InvoiceDocument.ContentType, pdf.Content)]),
            cancellationToken);
    }
}
