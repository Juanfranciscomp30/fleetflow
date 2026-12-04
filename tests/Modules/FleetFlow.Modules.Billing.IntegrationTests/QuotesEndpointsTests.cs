using System.Net;
using System.Net.Http.Json;
using System.Text;
using FleetFlow.Modules.Billing.Contracts.Invoices;
using FleetFlow.Modules.Billing.Contracts.Quotes;
using Microsoft.AspNetCore.Mvc;
using static FleetFlow.Modules.Billing.IntegrationTests.BillingApi;

namespace FleetFlow.Modules.Billing.IntegrationTests;

/// <summary>Spec 024 · Presupuestos de servicios discrecionales. Un test (o más) por criterio de aceptación.</summary>
[Collection(BillingApiCollection.Name)]
public sealed class QuotesEndpointsTests(BillingApiFactory factory)
{
    private const string QuotesUrl = "/api/billing/quotes";

    // El reloj de los tests está en el 15/12/2026 (Madrid).
    private static readonly DateOnly Today = new(2026, 12, 15);

    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();

    private HttpClient AdminA => factory.CreateClientFor(_tenantA, TestRoles.Admin);

    private HttpClient OfficeA => factory.CreateClientFor(_tenantA, TestRoles.Office);

    private static SaveQuoteRequest Excursion(Guid customerId, int passengers = 50, DateOnly? validUntil = null) =>
        new(
            customerId,
            new DateOnly(2027, 1, 20),
            "Valencia",
            "Teruel",
            passengers,
            [new QuoteLineRequest("Autocar 55 plazas · día completo", 1m, 600m), new QuoteLineRequest("Guía turístico", 2m, 75.5m)],
            ValidUntil: validUntil);

    // ---------- CA-1 ----------

    [Fact]
    public async Task CA1_alta_de_presupuesto_en_borrador_con_base_iva_y_total_calculados()
    {
        var customer = await OfficeA.CreateCustomerAsync(Customer("Colegio Sol", null, Tariff()));

        var response = await OfficeA.PostAsJsonAsync(QuotesUrl, Excursion(customer.Id));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var quote = (await response.Content.ReadFromJsonAsync<QuoteDto>())!;
        Assert.Equal($"{QuotesUrl}/{quote.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(QuoteStatus.Draft, quote.Status);
        Assert.Null(quote.Number);
        Assert.Equal(customer.Id, quote.CustomerId);
        Assert.Equal("Colegio Sol", quote.CustomerName);
        Assert.Equal(("Valencia", "Teruel", 50), (quote.Origin, quote.Destination, quote.Passengers));
        Assert.Equal(
            [new QuoteLineDto("Autocar 55 plazas · día completo", 1m, 600m, 600m), new QuoteLineDto("Guía turístico", 2m, 75.5m, 151m)],
            quote.Lines);
        Assert.Equal(10m, quote.VatRate);
        Assert.Equal(751m, quote.Subtotal);
        Assert.Equal(75.1m, quote.VatAmount);
        Assert.Equal(826.1m, quote.Total);
        Assert.Equal(Today.AddDays(30), quote.ValidUntil);

        var listed = Assert.Single((await OfficeA.GetFromJsonAsync<List<QuoteDto>>(QuotesUrl))!);
        Assert.Equal(quote.Id, listed.Id);
    }

    // ---------- CA-2 ----------

    [Fact]
    public async Task CA2_sin_origen_ni_lineas_devuelve_400_con_un_error_por_campo()
    {
        var customer = await OfficeA.CreateCustomerAsync(Customer("Colegio Sol"));
        var request = Excursion(customer.Id) with { Origin = " ", Lines = [] };

        var response = await OfficeA.PostAsJsonAsync(QuotesUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equivalent(new[] { "Origin", "Lines" }, problem!.Errors.Keys, strict: true);
        Assert.Empty((await OfficeA.GetFromJsonAsync<List<QuoteDto>>(QuotesUrl))!);
    }

    [Fact]
    public async Task CA2_una_linea_con_cantidad_0_devuelve_400_en_esa_linea()
    {
        var customer = await OfficeA.CreateCustomerAsync(Customer("Colegio Sol"));
        var request = Excursion(customer.Id) with { Lines = [new QuoteLineRequest("Autocar", 0m, 600m)] };

        var response = await OfficeA.PostAsJsonAsync(QuotesUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equivalent(new[] { "Lines[0].Quantity" }, problem!.Errors.Keys, strict: true);
    }

    // ---------- CA-3 ----------

    [Fact]
    public async Task CA3_enviar_numera_genera_el_pdf_lo_manda_por_correo_y_bloquea_la_edicion()
    {
        var email = $"colegio-{Guid.NewGuid():N}@example.com";
        await AdminA.SaveProfileAsync();
        var customer = await OfficeA.CreateCustomerAsync(Customer("Colegio Sol", email, Tariff()));
        var draft = await CreateQuoteAsync(OfficeA, Excursion(customer.Id));

        var response = await OfficeA.PostAsync($"{QuotesUrl}/{draft.Id}/send", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var sent = (await response.Content.ReadFromJsonAsync<QuoteDto>())!;
        Assert.Equal(QuoteStatus.Sent, sent.Status);
        Assert.Equal("P-2026-0001", sent.Number);
        Assert.NotNull(sent.SentAt);

        var pdf = await OfficeA.GetAsync($"{QuotesUrl}/{draft.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        Assert.Equal("presupuesto-P-2026-0001.pdf", pdf.Content.Headers.ContentDisposition?.FileNameStar ?? pdf.Content.Headers.ContentDisposition?.FileName);
        Assert.Equal("%PDF", Encoding.ASCII.GetString((await pdf.Content.ReadAsByteArrayAsync())[..4]));

        var message = await WaitForAsync(() => factory.Smtp.Messages.FirstOrDefault(m => m.To.Contains(email)), TimeSpan.FromSeconds(30));
        Assert.NotNull(message);
        Assert.Contains("Subject: Presupuesto P-2026-0001", message.Raw, StringComparison.Ordinal);
        Assert.Contains("presupuesto-P-2026-0001.pdf", message.Raw, StringComparison.Ordinal);

        var edit = await OfficeA.PutAsJsonAsync($"{QuotesUrl}/{draft.Id}", Excursion(customer.Id, passengers: 40));
        Assert.Equal(HttpStatusCode.Conflict, edit.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await OfficeA.PostAsync($"{QuotesUrl}/{draft.Id}/send", null)).StatusCode);
    }

    [Fact]
    public async Task CA3_un_borrador_se_puede_editar()
    {
        var customer = await OfficeA.CreateCustomerAsync(Customer("Colegio Sol"));
        var draft = await CreateQuoteAsync(OfficeA, Excursion(customer.Id));

        var response = await OfficeA.PutAsJsonAsync($"{QuotesUrl}/{draft.Id}", Excursion(customer.Id, passengers: 40) with { VatRate = 21m });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<QuoteDto>())!;
        Assert.Equal(40, updated.Passengers);
        Assert.Equal((21m, 157.71m, 908.71m), (updated.VatRate, updated.VatAmount, updated.Total));
    }

    // ---------- CA-4 ----------

    [Theory]
    [InlineData(QuoteStatus.Accepted)]
    [InlineData(QuoteStatus.Rejected)]
    public async Task CA4_un_presupuesto_enviado_se_acepta_o_se_rechaza(QuoteStatus status)
    {
        var quote = await CreateSentQuoteAsync();

        var response = await OfficeA.PostAsJsonAsync($"{QuotesUrl}/{quote.Id}/status", new ChangeQuoteStatusRequest(status));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(status, (await response.Content.ReadFromJsonAsync<QuoteDto>())!.Status);
        var filtered = await OfficeA.GetFromJsonAsync<List<QuoteDto>>($"{QuotesUrl}?status={status}");
        Assert.Equal(quote.Id, Assert.Single(filtered!).Id);
    }

    [Fact]
    public async Task CA4_aceptar_un_borrador_devuelve_409()
    {
        var customer = await OfficeA.CreateCustomerAsync(Customer("Colegio Sol"));
        var draft = await CreateQuoteAsync(OfficeA, Excursion(customer.Id));

        var response = await OfficeA.PostAsJsonAsync($"{QuotesUrl}/{draft.Id}/status", new ChangeQuoteStatusRequest(QuoteStatus.Accepted));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ---------- CA-5 ----------

    [Fact]
    public async Task CA5_un_presupuesto_enviado_caducado_aparece_como_expired_y_no_se_puede_aceptar()
    {
        var quote = await CreateSentQuoteAsync(validUntil: Today);

        factory.Clock.Now = BillingApiFactory.DefaultNow.AddDays(1); // ValidUntil fue ayer
        try
        {
            var detail = await OfficeA.GetFromJsonAsync<QuoteDto>($"{QuotesUrl}/{quote.Id}");
            Assert.Equal(QuoteStatus.Expired, detail!.Status);
            var expired = await OfficeA.GetFromJsonAsync<List<QuoteDto>>($"{QuotesUrl}?status=Expired");
            Assert.Equal(quote.Id, Assert.Single(expired!).Id);
            Assert.Empty((await OfficeA.GetFromJsonAsync<List<QuoteDto>>($"{QuotesUrl}?status=Sent"))!);

            var response = await OfficeA.PostAsJsonAsync($"{QuotesUrl}/{quote.Id}/status", new ChangeQuoteStatusRequest(QuoteStatus.Accepted));
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }
        finally
        {
            factory.Clock.Now = BillingApiFactory.DefaultNow;
        }
    }

    // ---------- CA-6 ----------

    [Fact]
    public async Task CA6_convertir_un_aceptado_crea_la_factura_con_las_mismas_lineas_y_el_siguiente_numero()
    {
        await AdminA.SaveProfileAsync();
        await OfficeA.CreateCustomerAsync(Customer("Empresa Luna", null, Tariff()));
        await AdminA.GenerateAsync(2026, 11); // ya existe la 2026-0001
        var quote = await CreateSentQuoteAsync(profileSaved: true);
        await OfficeA.PostAsJsonAsync($"{QuotesUrl}/{quote.Id}/status", new ChangeQuoteStatusRequest(QuoteStatus.Accepted));

        var response = await OfficeA.PostAsync($"{QuotesUrl}/{quote.Id}/invoice", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<QuoteInvoicedResult>())!;
        Assert.Equal("2026-0002", result.Number);
        var invoice = (await OfficeA.GetFromJsonAsync<InvoiceDto>($"{InvoicesUrl}/{result.InvoiceId}"))!;
        Assert.Equal("2026-0002", invoice.Number);
        Assert.Equal(quote.CustomerId, invoice.CustomerId);
        Assert.Equal(
            [new InvoiceLineDto("Autocar 55 plazas · día completo", 1m, 600m, 600m), new InvoiceLineDto("Guía turístico", 2m, 75.5m, 151m)],
            invoice.Lines);
        Assert.Equal((751m, 0.10m, 75.1m, 826.1m), (invoice.Subtotal, invoice.VatRate, invoice.VatAmount, invoice.Total));

        var invoiced = (await OfficeA.GetFromJsonAsync<QuoteDto>($"{QuotesUrl}/{quote.Id}"))!;
        Assert.Equal(QuoteStatus.Invoiced, invoiced.Status);
        Assert.Equal(result.InvoiceId, invoiced.InvoiceId);

        Assert.Equal(HttpStatusCode.Conflict, (await OfficeA.PostAsync($"{QuotesUrl}/{quote.Id}/invoice", null)).StatusCode);
        Assert.Equal(2, (await OfficeA.ListInvoicesAsync()).Count);
    }

    [Fact]
    public async Task CA6_convertir_un_presupuesto_no_aceptado_devuelve_409()
    {
        var quote = await CreateSentQuoteAsync();

        var response = await OfficeA.PostAsync($"{QuotesUrl}/{quote.Id}/invoice", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ---------- CA-7 ----------

    [Fact]
    public async Task CA7_dos_envios_a_la_vez_reciben_numeros_consecutivos_distintos()
    {
        await AdminA.SaveProfileAsync();
        var customer = await OfficeA.CreateCustomerAsync(Customer("Colegio Sol"));
        var first = await CreateQuoteAsync(OfficeA, Excursion(customer.Id));
        var second = await CreateQuoteAsync(OfficeA, Excursion(customer.Id));

        var responses = await Task.WhenAll(
            OfficeA.PostAsync($"{QuotesUrl}/{first.Id}/send", null),
            OfficeA.PostAsync($"{QuotesUrl}/{second.Id}/send", null));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var numbers = new List<string>();
        foreach (var r in responses)
        {
            numbers.Add((await r.Content.ReadFromJsonAsync<QuoteDto>())!.Number!);
        }

        Assert.Equal(["P-2026-0001", "P-2026-0002"], numbers.Order().ToArray());
    }

    // ---------- CA-8 ----------

    [Fact]
    public async Task CA8_otra_empresa_recibe_404_en_un_presupuesto_ajeno()
    {
        var quote = await CreateSentQuoteAsync();
        var officeB = factory.CreateClientFor(_tenantB);

        Assert.Equal(HttpStatusCode.NotFound, (await officeB.GetAsync($"{QuotesUrl}/{quote.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await officeB.PutAsJsonAsync($"{QuotesUrl}/{quote.Id}", Excursion(quote.CustomerId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await officeB.PostAsync($"{QuotesUrl}/{quote.Id}/send", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await officeB.PostAsJsonAsync($"{QuotesUrl}/{quote.Id}/status", new ChangeQuoteStatusRequest(QuoteStatus.Accepted))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await officeB.PostAsync($"{QuotesUrl}/{quote.Id}/invoice", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await officeB.GetAsync($"{QuotesUrl}/{quote.Id}/pdf")).StatusCode);
        Assert.Empty((await officeB.GetFromJsonAsync<List<QuoteDto>>(QuotesUrl))!);

        // Tampoco puede presupuestar a un cliente de A.
        var foreignCustomer = await officeB.PostAsJsonAsync(QuotesUrl, Excursion(quote.CustomerId));
        Assert.Equal(HttpStatusCode.BadRequest, foreignCustomer.StatusCode);
    }

    public static TheoryData<string, string> Endpoints => new()
    {
        { "GET", QuotesUrl },
        { "POST", QuotesUrl },
        { "GET", $"{QuotesUrl}/{Guid.NewGuid()}" },
        { "PUT", $"{QuotesUrl}/{Guid.NewGuid()}" },
        { "POST", $"{QuotesUrl}/{Guid.NewGuid()}/send" },
        { "POST", $"{QuotesUrl}/{Guid.NewGuid()}/status" },
        { "POST", $"{QuotesUrl}/{Guid.NewGuid()}/invoice" },
        { "GET", $"{QuotesUrl}/{Guid.NewGuid()}/pdf" },
    };

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task CA8_un_conductor_recibe_403_y_un_anonimo_401(string method, string url)
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(factory.CreateClientFor(_tenantA, TestRoles.Driver), method, url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(factory.CreateAnonymousClient(), method, url)).StatusCode);
    }

    // ---------- utilidades ----------

    private static async Task<QuoteDto> CreateQuoteAsync(HttpClient client, SaveQuoteRequest request)
    {
        var response = await client.PostAsJsonAsync(QuotesUrl, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<QuoteDto>())!;
    }

    private async Task<QuoteDto> CreateSentQuoteAsync(DateOnly? validUntil = null, bool profileSaved = false)
    {
        if (!profileSaved)
        {
            await AdminA.SaveProfileAsync();
        }

        var customer = await OfficeA.CreateCustomerAsync(Customer($"Cliente {Guid.NewGuid():N}"));
        var draft = await CreateQuoteAsync(OfficeA, Excursion(customer.Id, validUntil: validUntil));
        var response = await OfficeA.PostAsync($"{QuotesUrl}/{draft.Id}/send", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<QuoteDto>())!;
    }

    private static Task<HttpResponseMessage> Send(HttpClient client, string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new { });
        }

        return client.SendAsync(request);
    }

    private static async Task<T?> WaitForAsync<T>(Func<T?> probe, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            var value = probe();
            if (value is not null || DateTime.UtcNow > deadline)
            {
                return value;
            }

            await Task.Delay(250);
        }
    }
}
