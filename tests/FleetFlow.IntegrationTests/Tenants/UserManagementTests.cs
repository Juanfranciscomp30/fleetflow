using System.Net;
using System.Net.Http.Json;
using FleetFlow.IntegrationTests.Infrastructure;

namespace FleetFlow.IntegrationTests.Tenants;

/// <summary>Spec 01 · CA-10 a CA-13: usuarios y roles.</summary>
public sealed class UserManagementTests(FleetFlowApiFactory factory) : IClassFixture<FleetFlowApiFactory>
{
    [Fact]
    public async Task CA10_admin_crea_un_Driver_que_pertenece_a_su_empresa()
    {
        var (admin, tenant, _) = await factory.CreateAdminClientAsync();
        var email = TestData.UniqueEmail("driver");

        var response = await admin.PostAsJsonAsync("/api/users", new { email, password = TestData.Password, fullName = "Conductor Uno", role = "Driver" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<CreateUserResponse>())!;
        Assert.EndsWith($"/api/users/{created.UserId}", response.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);

        var driver = factory.CreateClient();
        await driver.AuthenticateAsync(email);
        var me = await driver.GetFromJsonAsync<MeResponse>("/api/me");
        Assert.Equal(tenant.TenantId, me!.TenantId);
        Assert.Equal("Driver", me.Role);
    }

    [Theory]
    [InlineData("Office")]
    [InlineData("Driver")]
    public async Task CA11_solo_Admin_puede_crear_usuarios(string role)
    {
        var (admin, _, _) = await factory.CreateAdminClientAsync();
        var client = await factory.CreateClientWithRoleAsync(admin, role);

        var response = await client.PostAsJsonAsync("/api/users", new { email = TestData.UniqueEmail("x"), password = TestData.Password, fullName = "X", role = "Driver" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CA12_Driver_no_puede_listar_usuarios()
    {
        var (admin, _, _) = await factory.CreateAdminClientAsync();
        var driver = await factory.CreateClientWithRoleAsync(admin, "Driver");

        var response = await driver.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CA13_rol_no_valido_devuelve_400()
    {
        var (admin, _, _) = await factory.CreateAdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/users", new { email = TestData.UniqueEmail("x"), password = TestData.Password, fullName = "X", role = "SuperAdmin" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
