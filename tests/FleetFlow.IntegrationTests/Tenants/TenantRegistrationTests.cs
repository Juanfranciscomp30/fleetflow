using System.Net;
using System.Net.Http.Json;
using FleetFlow.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FleetFlow.IntegrationTests.Tenants;

/// <summary>Spec 01 · CA-01 a CA-04: registro de empresa.</summary>
public sealed class TenantRegistrationTests(FleetFlowApiFactory factory) : IClassFixture<FleetFlowApiFactory>
{
    [Fact]
    public async Task CA01_registro_correcto_crea_la_empresa_y_un_usuario_Admin()
    {
        var client = factory.CreateClient();
        var adminEmail = TestData.UniqueEmail("admin");

        var response = await client.PostAsJsonAsync("/api/tenants", TestData.TenantBody(adminEmail: adminEmail));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<RegisterTenantResponse>();
        Assert.NotEqual(Guid.Empty, body!.TenantId);
        Assert.NotEqual(Guid.Empty, body.AdminUserId);

        await client.AuthenticateAsync(adminEmail);
        var me = await client.GetFromJsonAsync<MeResponse>("/api/me");
        Assert.Equal("Admin", me!.Role);
        Assert.Equal(body.TenantId, me.TenantId);
        Assert.Equal(body.AdminUserId, me.UserId);
    }

    [Fact]
    public async Task CA02_cif_duplicado_devuelve_409_con_ProblemDetails_y_no_crea_nada()
    {
        var client = factory.CreateClient();
        var taxId = TestData.UniqueTaxId();
        (await client.PostAsJsonAsync("/api/tenants", TestData.TenantBody(taxId: taxId))).EnsureSuccessStatusCode();
        var secondAdmin = TestData.UniqueEmail("admin2");

        var response = await client.PostAsJsonAsync("/api/tenants", TestData.TenantBody(taxId: taxId, adminEmail: secondAdmin));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(StatusCodes.Status409Conflict, problem!.Status);

        // No se ha creado el usuario de la segunda empresa: no puede hacer login.
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email = secondAdmin, password = TestData.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task CA03_email_duplicado_devuelve_409_y_no_crea_la_empresa()
    {
        var client = factory.CreateClient();
        var email = TestData.UniqueEmail("ana");
        await client.RegisterTenantAsync(email);
        var taxId = TestData.UniqueTaxId();

        var response = await client.PostAsJsonAsync("/api/tenants", TestData.TenantBody(taxId: taxId, adminEmail: email));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        // La empresa no se creó: su CIF sigue libre.
        var retry = await client.PostAsJsonAsync("/api/tenants", TestData.TenantBody(taxId: taxId));
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
    }

    public static TheoryData<string, object> InvalidBodies => new()
    {
        { "companyName", new { companyName = "", taxId = TestData.UniqueTaxId(), adminEmail = TestData.UniqueEmail("a"), adminPassword = TestData.Password, adminFullName = "Admin" } },
        { "adminEmail", new { companyName = "Acme", taxId = TestData.UniqueTaxId(), adminEmail = "no-es-un-email", adminPassword = TestData.Password, adminFullName = "Admin" } },
        { "adminPassword", new { companyName = "Acme", taxId = TestData.UniqueTaxId(), adminEmail = TestData.UniqueEmail("a"), adminPassword = "corta", adminFullName = "Admin" } },
        { "adminPassword", new { companyName = "Acme", taxId = TestData.UniqueTaxId(), adminEmail = TestData.UniqueEmail("a"), adminPassword = "sinmayusculas1", adminFullName = "Admin" } },
        { "taxId", new { companyName = "Acme", taxId = "12345", adminEmail = TestData.UniqueEmail("a"), adminPassword = TestData.Password, adminFullName = "Admin" } },
        { "adminFullName", new { companyName = "Acme", taxId = TestData.UniqueTaxId(), adminEmail = TestData.UniqueEmail("a"), adminPassword = TestData.Password, adminFullName = "" } },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task CA04_datos_no_validos_devuelven_400_con_errores_por_campo(string invalidField, object body)
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/tenants", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        Assert.Contains(invalidField, problem!.Errors.Keys);
    }
}
