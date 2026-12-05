using FleetFlow.Modules.Billing.Contracts.Customers;
using FleetFlow.Modules.Billing.Contracts.Invoices;
using FleetFlow.Modules.Billing.Contracts.Profile;
using FleetFlow.Modules.Billing.Contracts.Quotes;
using FleetFlow.Modules.Billing.Domain;

namespace FleetFlow.Modules.Billing.Application;

/// <summary>Mapeo manual entre dominio y DTOs (sin AutoMapper).</summary>
internal static class BillingMappings
{
    public static BillingProfileDto ToDto(this BillingProfile profile) =>
        new(profile.LegalName, profile.TaxId, profile.Address, profile.Email);

    public static TariffDto ToDto(this Tariff tariff) =>
        new(tariff.Description, tariff.RouteId, tariff.MonthlyFee, tariff.PricePerPassenger, tariff.Passengers);

    public static Tariff ToDomain(this TariffDto tariff) =>
        new(tariff.Description, tariff.RouteId, tariff.MonthlyFee, tariff.PricePerPassenger, tariff.Passengers);

    public static CustomerDto ToDto(this Customer customer) =>
        new(customer.Id, customer.Name, customer.TaxId, customer.Email, customer.Address, customer.Tariffs.Select(t => t.ToDto()).ToList());

    public static InvoiceSummaryDto ToSummaryDto(this Invoice invoice) =>
        new(invoice.Id, invoice.Number, invoice.Year, invoice.Month, invoice.CustomerId, invoice.CustomerName, invoice.Total, invoice.IssuedAt);

    public static InvoiceDto ToDto(this Invoice invoice) =>
        new(
            invoice.Id,
            invoice.Number,
            invoice.Year,
            invoice.Month,
            invoice.IssuedAt,
            invoice.CustomerId,
            new InvoicePartyDto(invoice.IssuerName, invoice.IssuerTaxId, invoice.IssuerAddress, invoice.IssuerEmail),
            new InvoicePartyDto(invoice.CustomerName, invoice.CustomerTaxId, invoice.CustomerAddress, invoice.CustomerEmail),
            invoice.Lines.Select(l => new InvoiceLineDto(l.Description, l.Quantity, l.UnitPrice, l.Amount)).ToList(),
            invoice.Subtotal,
            invoice.VatRate,
            invoice.VatAmount,
            invoice.Total);

    /// <summary><paramref name="today"/> decide si un enviado se ve caducado.</summary>
    public static QuoteDto ToDto(this Quote quote, DateOnly today) =>
        new(
            quote.Id,
            quote.Number,
            quote.StatusOn(today),
            quote.CustomerId,
            quote.CustomerName,
            quote.ServiceDate,
            quote.Origin,
            quote.Destination,
            quote.Passengers,
            quote.Lines.Select(l => new QuoteLineDto(l.Concept, l.Quantity, l.UnitPrice, l.Amount)).ToList(),
            quote.VatRate,
            quote.Subtotal,
            quote.VatAmount,
            quote.Total,
            quote.ValidUntil,
            quote.CreatedAt,
            quote.SentAt,
            quote.InvoiceId);
}
