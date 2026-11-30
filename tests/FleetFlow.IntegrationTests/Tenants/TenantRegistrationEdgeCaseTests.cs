using System.Net;
using System.Net.Http.Json;
using FleetFlow.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Http;

namespace FleetFlow.IntegrationTests.Tenants;

/// <summary>
/// Casos límite que salieron en la revisión de la PR: entradas que antes acababan en 500
/// o con el error en el campo equivocado. Complementan CA-04 sin tocar sus tests.
/// </summary>
public sealed class TenantRegistrationEdgeCaseTests(FleetFlowApiFactory factory) : IClassFixture<FleetFlowApiFactory>
{
    [Theory]
    [InlineData("companyName")]
    [InlineData("adminFullName")]
    [InlineData("adminEmail")]
    public async Task CA04_un_campo_demasiado_largo_devuelve_400_en_ese_campo(string field)
    {
        var client = factory.CreateClient();
        var tooLong = new string('a', 300);
        var body = new Dictionary<string, string>
        {
            ["companyName"] = field == "companyName" ? tooLong : TestData.UniqueCompanyName(),
            ["taxId"] = TestData.UniqueTaxId(),
            ["adminEmail"] = field == "adminEmail" ? $"{tooLong}@test.es" : TestData.UniqueEmail("admin"),
            ["adminPassword"] = TestData.Password,
            ["adminFullName"] = field == "adminFullName" ? tooLong : "Admin Test",
        };

        var response = await client.PostAsJsonAsync("/api/tenants", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        Assert.Contains(field, problem!.Errors.Keys);
    }

    [Fact]
    public async Task CA01_un_email_con_enie_y_tildes_se_registra()
    {
        var client = factory.CreateClient();
        var email = $"muñoz.garcía-{Guid.NewGuid():N}@acme.es";

        var response = await client.PostAsJsonAsync("/api/tenants", TestData.TenantBody(adminEmail: email));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await client.AuthenticateAsync(email);
        var me = await client.GetFromJsonAsync<MeResponse>("/api/me");
        Assert.Equal(email, me!.Email);
    }

    [Fact]
    public async Task CA10_un_campo_demasiado_largo_al_crear_usuario_devuelve_400()
    {
        var (admin, _, _) = await factory.CreateAdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/users", new { email = TestData.UniqueEmail("x"), password = TestData.Password, fullName = new string('a', 300), role = "Driver" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        Assert.Contains("fullName", problem!.Errors.Keys);
    }

    [Fact]
    public async Task Registrar_una_empresa_con_sesion_iniciada_devuelve_400_y_no_500()
    {
        var (admin, _, _) = await factory.CreateAdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/tenants", TestData.TenantBody());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
