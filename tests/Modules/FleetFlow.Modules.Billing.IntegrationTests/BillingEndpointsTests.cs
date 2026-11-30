using System.Net;
using System.Net.Http.Json;
using System.Text;
using FleetFlow.Modules.Billing.Contracts.Customers;
using FleetFlow.Modules.Billing.Contracts.Invoices;
using FleetFlow.Modules.Billing.Contracts.Profile;
using Hangfire;
using Hangfire.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static FleetFlow.Modules.Billing.IntegrationTests.BillingApi;

namespace FleetFlow.Modules.Billing.IntegrationTests;

/// <summary>Spec 004 · Facturación mensual con PDF y correo. Un test (o teoría) por criterio de aceptación.</summary>
[Collection(BillingApiCollection.Name)]
public sealed class BillingEndpointsTests(BillingApiFactory factory)
{
    // Cada test usa empresas nuevas: comparten base de datos pero no datos.
    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();

    private HttpClient AdminA => factory.CreateClientFor(_tenantA, TestRoles.Admin);

    private HttpClient OfficeA => factory.CreateClientFor(_tenantA, TestRoles.Office);

    // ---------- CA-1 ----------

    [Fact]
    public async Task CA1_el_admin_guarda_y_consulta_el_perfil_de_facturacion()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await OfficeA.GetAsync(ProfileUrl)).StatusCode);

        var saved = await AdminA.PutAsJsonAsync(ProfileUrl, Profile);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var updated = Profile with { Address = "C/ Nueva 2, Sevilla" };
        Assert.Equal(HttpStatusCode.OK, (await AdminA.PutAsJsonAsync(ProfileUrl, updated)).StatusCode);

        var profile = await OfficeA.GetFromJsonAsync<BillingProfileDto>(ProfileUrl);
        Assert.Equal(new BillingProfileDto(updated.LegalName!, updated.TaxId!, updated.Address!, updated.Email), profile);
    }

    [Fact]
    public async Task CA1_perfil_con_datos_vacios_devuelve_400_con_un_error_por_campo()
    {
        var response = await AdminA.PutAsJsonAsync(ProfileUrl, new SaveBillingProfileRequest("", " ", null, "no-es-un-email"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equivalent(new[] { "LegalName", "TaxId", "Address", "Email" }, problem!.Errors.Keys, strict: true);
    }

    [Fact]
    public async Task CA1_un_usuario_de_oficina_no_puede_guardar_el_perfil()
    {
        var response = await OfficeA.PutAsJsonAsync(ProfileUrl, Profile);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---------- CA-2 ----------

    [Fact]
    public async Task CA2_alta_de_cliente_con_tarifas_devuelve_201_con_location()
    {
        var request = Customer("Colegio Sol", "colegio@example.com", Tariff("Ruta 1"), Tariff("Ruta 2", 500m, 0m, 0));

        var response = await OfficeA.PostAsJsonAsync(CustomersUrl, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<CustomerDto>();
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal("Colegio Sol", created.Name);
        Assert.Equal("colegio@example.com", created.Email);
        Assert.Equal(request.Tariffs, created.Tariffs);
        Assert.Equal($"{CustomersUrl}/{created.Id}", response.Headers.Location?.OriginalString);

        var detail = await OfficeA.GetFromJsonAsync<CustomerDto>($"{CustomersUrl}/{created.Id}");
        Assert.Equivalent(created, detail, strict: true);
    }

    // ---------- CA-3 ----------

    [Fact]
    public async Task CA3_cliente_con_datos_invalidos_devuelve_400_con_un_error_por_campo_y_no_crea_nada()
    {
        var request = new SaveCustomerRequest(" ", null, "sin-arroba", null, [Tariff(monthlyFee: -1m)]);

        var response = await OfficeA.PostAsJsonAsync(CustomersUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equivalent(new[] { "Name", "Email", "Tariffs[0].MonthlyFee" }, problem!.Errors.Keys, strict: true);
        Assert.Empty((await OfficeA.GetFromJsonAsync<List<CustomerDto>>(CustomersUrl))!);
    }

    [Fact]
    public async Task CA3_una_tarifa_sin_ningun_importe_devuelve_400()
    {
        var request = Customer("Colegio Sol", null, Tariff(monthlyFee: 0m, pricePerPassenger: 0m, passengers: 0));

        var response = await OfficeA.PostAsJsonAsync(CustomersUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equivalent(new[] { "Tariffs[0]" }, problem!.Errors.Keys, strict: true);
    }

    // ---------- CA-4 ----------

    [Fact]
    public async Task CA4_nombre_de_cliente_repetido_en_la_empresa_devuelve_409_pero_otra_empresa_puede_usarlo()
    {
        await OfficeA.CreateCustomerAsync(Customer("Colegio Sol"));

        var duplicate = await OfficeA.PostAsJsonAsync(CustomersUrl, Customer("colegio sol"));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var otherTenant = await factory.CreateClientFor(_tenantB).PostAsJsonAsync(CustomersUrl, Customer("Colegio Sol"));
        Assert.Equal(HttpStatusCode.Created, otherTenant.StatusCode);
    }

    // ---------- CA-5 ----------

    [Fact]
    public async Task CA5_edicion_de_cliente_reemplaza_email_y_tarifas()
    {
        var customer = await OfficeA.CreateCustomerAsync(Customer("Colegio Sol", null, Tariff("Ruta 1"), Tariff("Ruta 2")));
        var changes = Customer("Colegio Sol", "nuevo@example.com", Tariff("Ruta 3", 750m, 0m, 0));

        var response = await OfficeA.PutAsJsonAsync($"{CustomersUrl}/{customer.Id}", changes);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await OfficeA.GetFromJsonAsync<CustomerDto>($"{CustomersUrl}/{customer.Id}");
        Assert.Equal("nuevo@example.com", detail!.Email);
        Assert.Equal(changes.Tariffs, detail.Tariffs);
    }

    // ---------- CA-6 ----------

    [Fact]
    public async Task CA6_genera_la_factura_de_un_mes_cerrado_con_lineas_iva_y_total()
    {
        await AdminA.SaveProfileAsync();
        var customer = await OfficeA.CreateCustomerAsync(Customer("Colegio Sol", null, Tariff("Ruta 1", 1000m, 15m, 20)));

        var result = await AdminA.GenerateAsync(2026, 10);

        Assert.Equal(new GenerateInvoicesResult(1, 0), result);
        var summary = Assert.Single(await OfficeA.ListInvoicesAsync());
        var invoice = await OfficeA.GetFromJsonAsync<InvoiceDto>($"{InvoicesUrl}/{summary.Id}");
        Assert.NotNull(invoice);
        Assert.Equal("2026-0001", invoice.Number);
        Assert.Equal((2026, 10), (invoice.Year, invoice.Month));
        Assert.Equal(customer.Id, invoice.CustomerId);
        Assert.Equal("Colegio Sol", invoice.Customer.Name);
        Assert.Equal(Profile.LegalName, invoice.Issuer.Name);
        Assert.Equal(Profile.TaxId, invoice.Issuer.TaxId);
        Assert.Collection(
            invoice.Lines,
            l => Assert.Equal(new InvoiceLineDto("Ruta 1 · cuota mensual 10/2026", 1m, 1000m, 1000m), l),
            l => Assert.Equal(new InvoiceLineDto("Ruta 1 · pasajeros", 20m, 15m, 300m), l));
        Assert.Equal(1300m, invoice.Subtotal);
        Assert.Equal(0.10m, invoice.VatRate);
        Assert.Equal(130m, invoice.VatAmount);
        Assert.Equal(1430m, invoice.Total);
        Assert.Equal(new InvoiceSummaryDto(invoice.Id, "2026-0001", 2026, 10, customer.Id, "Colegio Sol", 1430m, invoice.IssuedAt), summary);
    }

    // ---------- CA-7 ----------

    [Fact]
    public async Task CA7_generar_dos_veces_no_duplica_y_la_numeracion_es_correlativa()
    {
        await AdminA.SaveProfileAsync();
        await OfficeA.CreateCustomerAsync(Customer("A · Colegio Sol", null, Tariff()));
        Assert.Equal(new GenerateInvoicesResult(1, 0), await AdminA.GenerateAsync(2026, 10));

        Assert.Equal(new GenerateInvoicesResult(0, 1), await AdminA.GenerateAsync(2026, 10));

        await OfficeA.CreateCustomerAsync(Customer("B · Empresa Luna", null, Tariff("Lanzadera", 2000m, 0m, 0)));
        await OfficeA.CreateCustomerAsync(Customer("C · Sin tarifas"));
        Assert.Equal(new GenerateInvoicesResult(2, 1), await AdminA.GenerateAsync(2026, 11));

        var november = await OfficeA.ListInvoicesAsync("?year=2026&month=11");
        Assert.Equal(["2026-0002", "2026-0003"], november.Select(i => i.Number).Order().ToArray());
        Assert.Equal(3, (await OfficeA.ListInvoicesAsync()).Count);
    }

    // ---------- CA-8 ----------

    [Theory]
    [InlineData(2026, 12)] // mes en curso (el reloj de los tests está en el 15/12/2026)
    [InlineData(2027, 1)] // mes futuro
    [InlineData(2026, 13)] // mes inválido
    [InlineData(2026, 0)]
    public async Task CA8_solo_se_facturan_meses_cerrados(int year, int month)
    {
        await AdminA.SaveProfileAsync();
        await OfficeA.CreateCustomerAsync(Customer("Colegio Sol", null, Tariff()));

        var response = await AdminA.PostAsJsonAsync(GenerateUrl, new GenerateInvoicesRequest(year, month));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await OfficeA.ListInvoicesAsync());
    }

    [Fact]
    public async Task CA8_sin_perfil_de_facturacion_devuelve_409_y_no_crea_nada()
    {
        await OfficeA.CreateCustomerAsync(Customer("Colegio Sol", null, Tariff()));

        var response = await AdminA.PostAsJsonAsync(GenerateUrl, new GenerateInvoicesRequest(2026, 10));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Empty(await OfficeA.ListInvoicesAsync());
    }

    // ---------- CA-9 ----------

    [Fact]
    public async Task CA9_lista_las_facturas_mas_recientes_primero_y_filtra_por_periodo()
    {
        await AdminA.SaveProfileAsync();
        await OfficeA.CreateCustomerAsync(Customer("Colegio Sol", null, Tariff()));
        await AdminA.GenerateAsync(2026, 9);
        await AdminA.GenerateAsync(2026, 10);

        var all = await OfficeA.ListInvoicesAsync();
        Assert.Equal([(2026, 10), (2026, 9)], all.Select(i => (i.Year, i.Month)).ToArray());

        var september = await OfficeA.ListInvoicesAsync("?year=2026&month=9");
        Assert.Equal("2026-0001", Assert.Single(september).Number);
    }

    [Fact]
    public async Task CA9_descarga_el_pdf_de_una_factura()
    {
        await AdminA.SaveProfileAsync();
        await OfficeA.CreateCustomerAsync(Customer("Colegio Sol", null, Tariff()));
        await AdminA.GenerateAsync(2026, 10);
        var invoice = Assert.Single(await OfficeA.ListInvoicesAsync());

        var response = await OfficeA.GetAsync($"{InvoicesUrl}/{invoice.Id}/pdf");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("factura-2026-0001.pdf", response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 1000, "El PDF parece vacío.");
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    // ---------- CA-10 ----------

    [Fact]
    public async Task CA10_otra_empresa_no_ve_ni_toca_clientes_ni_facturas_ajenos()
    {
        await AdminA.SaveProfileAsync();
        var customer = await OfficeA.CreateCustomerAsync(Customer("Colegio Sol", null, Tariff()));
        await AdminA.GenerateAsync(2026, 10);
        var invoice = Assert.Single(await OfficeA.ListInvoicesAsync());

        var officeB = factory.CreateClientFor(_tenantB);
        var adminB = factory.CreateClientFor(_tenantB, TestRoles.Admin);

        Assert.Equal(HttpStatusCode.NotFound, (await officeB.GetAsync($"{CustomersUrl}/{customer.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await officeB.PutAsJsonAsync($"{CustomersUrl}/{customer.Id}", Customer("Hackeado"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await officeB.GetAsync($"{InvoicesUrl}/{invoice.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await officeB.GetAsync($"{InvoicesUrl}/{invoice.Id}/pdf")).StatusCode);
        Assert.Empty((await officeB.GetFromJsonAsync<List<CustomerDto>>(CustomersUrl))!);
        Assert.Empty(await officeB.ListInvoicesAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await officeB.GetAsync(ProfileUrl)).StatusCode);

        // B factura su propio mes: no toca las facturas de A y empieza su propia numeración.
        await adminB.SaveProfileAsync();
        await officeB.CreateCustomerAsync(Customer("Colegio Sol", null, Tariff()));
        Assert.Equal(new GenerateInvoicesResult(1, 0), await adminB.GenerateAsync(2026, 10));
        Assert.Equal("2026-0001", Assert.Single(await officeB.ListInvoicesAsync()).Number);
        Assert.Equal("Colegio Sol", (await OfficeA.GetFromJsonAsync<CustomerDto>($"{CustomersUrl}/{customer.Id}"))!.Name);
        Assert.Single(await OfficeA.ListInvoicesAsync());
    }

    // ---------- CA-11 ----------

    public static TheoryData<string, string> Endpoints => new()
    {
        { "GET", ProfileUrl },
        { "PUT", ProfileUrl },
        { "GET", CustomersUrl },
        { "POST", CustomersUrl },
        { "GET", $"{CustomersUrl}/{Guid.NewGuid()}" },
        { "PUT", $"{CustomersUrl}/{Guid.NewGuid()}" },
        { "POST", GenerateUrl },
        { "GET", InvoicesUrl },
        { "GET", $"{InvoicesUrl}/{Guid.NewGuid()}" },
        { "GET", $"{InvoicesUrl}/{Guid.NewGuid()}/pdf" },
    };

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task CA11_un_usuario_anonimo_recibe_401(string method, string url)
    {
        var response = await Send(factory.CreateAnonymousClient(), method, url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task CA11_un_conductor_o_un_usuario_sin_empresa_recibe_403(string method, string url)
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(factory.CreateClientFor(_tenantA, TestRoles.Driver), method, url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(factory.CreateClientFor(null, TestRoles.Admin), method, url)).StatusCode);
    }

    [Fact]
    public async Task CA11_un_usuario_de_oficina_no_puede_generar_facturas()
    {
        await AdminA.SaveProfileAsync();

        var response = await OfficeA.PostAsJsonAsync(GenerateUrl, new GenerateInvoicesRequest(2026, 10));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---------- CA-12 ----------

    [Fact]
    public async Task CA12_al_emitir_una_factura_se_envia_un_correo_con_el_pdf_mediante_el_outbox()
    {
        var email = $"colegio-{Guid.NewGuid():N}@example.com";
        await AdminA.SaveProfileAsync();
        await OfficeA.CreateCustomerAsync(Customer("Colegio Sol", email, Tariff()));

        await AdminA.GenerateAsync(2026, 10);

        var message = await WaitForAsync(() => factory.Smtp.Messages.FirstOrDefault(m => m.To.Contains(email)), TimeSpan.FromSeconds(30));
        Assert.NotNull(message);
        Assert.Contains("Subject: Factura 2026-0001", message.Raw, StringComparison.Ordinal);
        Assert.Contains("application/pdf", message.Raw, StringComparison.Ordinal);
        Assert.Contains("factura-2026-0001.pdf", message.Raw, StringComparison.Ordinal);

        var invoice = Assert.Single(await OfficeA.ListInvoicesAsync());
        var processed = await WaitForAsync(() => OutboxProcessedAsync(invoice.Id), TimeSpan.FromSeconds(10));
        Assert.True(processed, "El mensaje del Outbox debería quedar procesado.");
    }

    // ---------- CA-13 ----------

    [Fact]
    public void CA13_el_job_mensual_esta_registrado_en_hangfire_el_dia_1_a_las_6()
    {
        using var connection = factory.Services.GetRequiredService<JobStorage>().GetConnection();

        var job = Assert.Single(connection.GetRecurringJobs(), j => j.Id == "billing:monthly-invoices");
        Assert.Equal("0 6 1 * *", job.Cron);
    }

    [Fact]
    public async Task CA13_el_job_del_1_de_diciembre_factura_noviembre_de_todas_las_empresas()
    {
        var adminB = factory.CreateClientFor(_tenantB, TestRoles.Admin);
        foreach (var admin in new[] { AdminA, adminB })
        {
            await admin.SaveProfileAsync();
            await admin.CreateCustomerAsync(Customer("Colegio Sol", null, Tariff()));
        }

        factory.Clock.Now = new DateTimeOffset(2026, 12, 1, 5, 0, 0, TimeSpan.Zero); // 06:00 en Madrid
        try
        {
            factory.Services.GetRequiredService<IRecurringJobManager>().Trigger("billing:monthly-invoices");

            foreach (var admin in new[] { AdminA, adminB })
            {
                var invoices = await WaitForAsync(
                    async () => await admin.ListInvoicesAsync() is { Count: > 0 } list ? list : null,
                    TimeSpan.FromSeconds(60));
                var invoice = Assert.Single(invoices!);
                Assert.Equal((2026, 11, "2026-0001"), (invoice.Year, invoice.Month, invoice.Number));
            }
        }
        finally
        {
            factory.Clock.Now = BillingApiFactory.DefaultNow;
        }
    }

    // ---------- utilidades ----------

    private static Task<HttpResponseMessage> Send(HttpClient client, string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new { });
        }

        return client.SendAsync(request);
    }

    private async Task<bool> OutboxProcessedAsync(Guid invoiceId)
    {
        var dataSource = factory.Services.GetRequiredService<NpgsqlDataSource>();
        await using var command = dataSource.CreateCommand(
            "SELECT count(*) FROM billing.outbox_messages WHERE processed_at IS NOT NULL AND content::text LIKE '%' || @id || '%'");
        command.Parameters.AddWithValue("id", invoiceId.ToString());
        return (long)(await command.ExecuteScalarAsync())! > 0;
    }

    private static Task<T?> WaitForAsync<T>(Func<T?> probe, TimeSpan timeout) =>
        WaitForAsync(() => Task.FromResult(probe()), timeout);

    private static async Task<T?> WaitForAsync<T>(Func<Task<T?>> probe, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            var value = await probe();
            if (value is not null && !Equals(value, default(T)) || DateTime.UtcNow > deadline)
            {
                return value;
            }

            await Task.Delay(250);
        }
    }
}
