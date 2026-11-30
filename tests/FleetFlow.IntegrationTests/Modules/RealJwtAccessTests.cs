using System.Net;
using FleetFlow.IntegrationTests.Infrastructure;

namespace FleetFlow.IntegrationTests.Modules;

/// <summary>Spec 013 · CA-5 a CA-7: los módulos aceptan el JWT real que emite Tenants.</summary>
public sealed class RealJwtAccessTests(FleetFlowApiFactory factory) : IClassFixture<FleetFlowApiFactory>
{
    public static TheoryData<string> ModuleEndpoints =>
    [
        "/api/fleet/vehicles",
        "/api/routes",
        "/api/incidents",
        "/api/billing/invoices",
    ];

    [Theory]
    [MemberData(nameof(ModuleEndpoints))]
    public async Task CA5_el_admin_con_el_jwt_real_accede_a_los_modulos(string url)
    {
        var (admin, _, _) = await factory.CreateAdminClientAsync();

        var response = await admin.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CA6_el_conductor_con_el_jwt_real_no_ve_la_flota_pero_si_las_incidencias()
    {
        var (admin, _, _) = await factory.CreateAdminClientAsync();
        var driver = await factory.CreateClientWithRoleAsync(admin, "Driver");

        var fleet = await driver.GetAsync("/api/fleet/vehicles");
        var incidents = await driver.GetAsync("/api/incidents");

        Assert.Equal(HttpStatusCode.Forbidden, fleet.StatusCode);
        Assert.Equal(HttpStatusCode.OK, incidents.StatusCode);
    }

    [Theory]
    [MemberData(nameof(ModuleEndpoints))]
    public async Task CA7_sin_token_devuelve_401(string url)
    {
        var response = await factory.CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
