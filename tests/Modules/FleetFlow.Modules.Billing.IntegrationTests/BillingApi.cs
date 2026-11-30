using System.Net;
using System.Net.Http.Json;
using FleetFlow.Modules.Billing.Contracts.Customers;
using FleetFlow.Modules.Billing.Contracts.Invoices;
using FleetFlow.Modules.Billing.Contracts.Profile;

namespace FleetFlow.Modules.Billing.IntegrationTests;

/// <summary>Atajos para preparar datos en los tests de Billing.</summary>
public static class BillingApi
{
    public const string ProfileUrl = "/api/billing/profile";
    public const string CustomersUrl = "/api/billing/customers";
    public const string InvoicesUrl = "/api/billing/invoices";
    public const string GenerateUrl = "/api/billing/invoices/generate";

    public static readonly SaveBillingProfileRequest Profile =
        new("Autocares Sol S.L.", "B12345678", "C/ Mayor 1, 41001 Sevilla", "facturas@autocaressol.es");

    public static TariffDto Tariff(string description = "Ruta 1 · Colegio", decimal monthlyFee = 1000m, decimal pricePerPassenger = 15m, int passengers = 20) =>
        new(description, null, monthlyFee, pricePerPassenger, passengers);

    public static SaveCustomerRequest Customer(string name, string? email = null, params TariffDto[] tariffs) =>
        new(name, "Q4100000A", email ?? $"{Guid.NewGuid():N}@example.com", "Av. de la Palmera 10, Sevilla", tariffs);

    public static async Task SaveProfileAsync(this HttpClient admin)
    {
        var response = await admin.PutAsJsonAsync(ProfileUrl, Profile);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public static async Task<CustomerDto> CreateCustomerAsync(this HttpClient client, SaveCustomerRequest request)
    {
        var response = await client.PostAsJsonAsync(CustomersUrl, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CustomerDto>())!;
    }

    public static async Task<GenerateInvoicesResult> GenerateAsync(this HttpClient admin, int year, int month)
    {
        var response = await admin.PostAsJsonAsync(GenerateUrl, new GenerateInvoicesRequest(year, month));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<GenerateInvoicesResult>())!;
    }

    public static async Task<List<InvoiceSummaryDto>> ListInvoicesAsync(this HttpClient client, string query = "")
    {
        var response = await client.GetAsync(InvoicesUrl + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<InvoiceSummaryDto>>())!;
    }
}
