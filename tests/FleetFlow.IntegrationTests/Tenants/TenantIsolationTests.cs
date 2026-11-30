using System.Net;
using System.Net.Http.Json;
using FleetFlow.IntegrationTests.Infrastructure;

namespace FleetFlow.IntegrationTests.Tenants;

/// <summary>Spec 01 · CA-14 a CA-16: una empresa nunca ve ni toca datos de otra.</summary>
public sealed class TenantIsolationTests(FleetFlowApiFactory factory) : IClassFixture<FleetFlowApiFactory>
{
    [Fact]
    public async Task CA14_el_listado_de_usuarios_solo_incluye_los_de_mi_empresa()
    {
        var (adminA, _, adminAEmail) = await factory.CreateAdminClientAsync();
        var emailsA = new[] { adminAEmail, TestData.UniqueEmail("office-a"), TestData.UniqueEmail("driver-a") };
        await adminA.CreateUserAsync(emailsA[1], "Office");
        await adminA.CreateUserAsync(emailsA[2], "Driver");
        var (adminB, _, _) = await factory.CreateAdminClientAsync();
        await adminB.CreateUserAsync(TestData.UniqueEmail("driver-b"), "Driver");

        var users = await adminA.GetFromJsonAsync<List<UserResponse>>("/api/users");

        Assert.Equal(3, users!.Count);
        Assert.Equal(emailsA.Order(), users.Select(u => u.Email).Order());
    }

    [Fact]
    public async Task CA15_Admin_de_A_recibe_404_al_pedir_un_usuario_de_B()
    {
        var client = factory.CreateClient();
        var adminA = TestData.UniqueEmail("admin-a");
        await client.RegisterTenantAsync(adminA);
        var tenantB = await client.RegisterTenantAsync(TestData.UniqueEmail("admin-b"));
        await client.AuthenticateAsync(adminA);

        var response = await client.GetAsync($"/api/users/{tenantB.AdminUserId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CA16_el_tenantId_enviado_en_el_cuerpo_se_ignora()
    {
        var (adminA, tenantA, _) = await factory.CreateAdminClientAsync();
        var (_, tenantB, _) = await factory.CreateAdminClientAsync();
        var email = TestData.UniqueEmail("intruso");

        var response = await adminA.PostAsJsonAsync("/api/users", new
        {
            email,
            password = TestData.Password,
            fullName = "Intruso",
            role = "Driver",
            tenantId = tenantB.TenantId,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<CreateUserResponse>())!;
        Assert.Equal(HttpStatusCode.OK, (await adminA.GetAsync($"/api/users/{created.UserId}")).StatusCode);

        var user = factory.CreateClient();
        await user.AuthenticateAsync(email);
        var me = await user.GetFromJsonAsync<MeResponse>("/api/me");
        Assert.Equal(tenantA.TenantId, me!.TenantId);
    }
}
