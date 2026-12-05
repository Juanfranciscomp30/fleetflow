using System.Globalization;

using FleetFlow.Modules.Billing.Contracts.Invoices;
using FleetFlow.Modules.Billing.Contracts.Quotes;
using FleetFlow.Modules.Notifications.Email;
using FleetFlow.SharedKernel.Messaging;

namespace FleetFlow.Modules.Notifications.Billing;

/// <summary>
/// Envía el presupuesto recién enviado al cliente con el PDF adjunto (spec 024, CA-3).
/// Llega por el Outbox de Billing; el PDF se pide a Billing por su contrato <see cref="IQuoteDocuments"/>.
/// </summary>
internal sealed class QuoteSentEmailHandler(IQuoteDocuments documents, IEmailSender sender)
    : IIntegrationEventHandler<QuoteSentIntegrationEvent>
{
    public async Task HandleAsync(QuoteSentIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        var pdf = await documents.GetPdfAsync(integrationEvent.TenantId, integrationEvent.QuoteId, cancellationToken)
            ?? throw new InvalidOperationException($"El presupuesto {integrationEvent.QuoteId} no existe o no se ha enviado.");

        var total = integrationEvent.Total.ToString("#,##0.00", new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "." });
        var validUntil = integrationEvent.ValidUntil.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        var body = $"""
            Hola, {integrationEvent.CustomerName}:

            Te enviamos adjunto el presupuesto {integrationEvent.Number} por un importe total de {total} €, válido hasta el {validUntil}.

            Para aceptarlo, responde a este correo.

            Un saludo.
            """;

        await sender.SendAsync(
            new EmailMessage(
                integrationEvent.CustomerEmail,
                $"Presupuesto {integrationEvent.Number}",
                body,
                [new EmailAttachment(pdf.FileName, InvoiceDocument.ContentType, pdf.Content)]),
            cancellationToken);
    }
}
