using System.Net;
using System.Net.Http.Json;
using FleetFlow.Modules.Billing.Contracts.Quotes;
using Microsoft.AspNetCore.Mvc;
using static FleetFlow.Modules.Billing.IntegrationTests.BillingApi;

namespace FleetFlow.Modules.Billing.IntegrationTests;

/// <summary>Spec 024 · validaciones añadidas en la revisión de la PR (importes fuera de las columnas numeric(12,2)).</summary>
[Collection(BillingApiCollection.Name)]
public sealed class QuotesValidationTests(BillingApiFactory factory)
{
    [Fact]
    public async Task CA2_una_linea_de_mas_de_un_millon_devuelve_400_y_no_un_500()
    {
        var office = factory.CreateClientFor(Guid.NewGuid());
        var customer = await office.CreateCustomerAsync(Customer("Colegio Sol"));
        var request = new SaveQuoteRequest(
            customer.Id, new DateOnly(2027, 1, 20), "Valencia", "Teruel", 50, [new QuoteLineRequest("Autocar", 10_000m, 1_000_000m)]);

        var response = await office.PostAsJsonAsync("/api/billing/quotes", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equivalent(new[] { "Lines[0]" }, problem!.Errors.Keys, strict: true);
    }
}
