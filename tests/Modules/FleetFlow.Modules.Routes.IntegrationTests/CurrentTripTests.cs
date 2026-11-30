using System.Net;
using System.Net.Http.Json;
using FleetFlow.Modules.Routes.Contracts.Trips;
using static FleetFlow.Modules.Routes.IntegrationTests.RoutesTestData;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>Spec 015 · Viaje en curso de una ruta para la pantalla del conductor (CA-1, CA-2).</summary>
[Collection(RoutesApiCollection.Name)]
public sealed class CurrentTripTests(RoutesApiFactory factory)
{
    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _driverId = Guid.NewGuid();

    private static string Url(Guid routeId) => $"/api/routes/{routeId}/trips/current";

    [Fact]
    public async Task CA1_el_conductor_ve_el_viaje_en_curso_de_su_ruta_o_404_si_no_hay()
    {
        var office = factory.CreateClientFor(_tenantA);
        var route = await CreateRouteAsync(office, "Colegio – mañana");
        await AssignAsync(office, route.Id, Guid.NewGuid(), _driverId);
        await AddPassengerAsync(office, route.Id, "Lucía", route.Stops[0].Id);
        var driver = factory.CreateClientFor(_tenantA, TestRoles.Driver, _driverId);

        Assert.Equal(HttpStatusCode.NotFound, (await driver.GetAsync(Url(route.Id))).StatusCode);

        var started = await (await driver.PostAsync($"/api/routes/{route.Id}/trips", null)).Content.ReadFromJsonAsync<TripDto>();
        var current = await driver.GetFromJsonAsync<TripDto>(Url(route.Id));

        Assert.Equal((started!.Id, TripStatuses.InProgress), (current!.Id, current.Status));
        Assert.Equal(["Lucía"], current.Passengers.Select(p => p.FullName));

        (await driver.PostAsync($"/api/routes/trips/{started.Id}/finish", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await driver.GetAsync(Url(route.Id))).StatusCode);
    }

    [Fact]
    public async Task CA2_otro_conductor_otra_empresa_y_anonimo_no_ven_el_viaje()
    {
        var office = factory.CreateClientFor(_tenantA);
        var route = await CreateRouteAsync(office, "Colegio – tarde");
        await AssignAsync(office, route.Id, Guid.NewGuid(), _driverId);
        (await office.PostAsync($"/api/routes/{route.Id}/trips", null)).EnsureSuccessStatusCode();

        var otherDriver = await factory.CreateClientFor(_tenantA, TestRoles.Driver, Guid.NewGuid()).GetAsync(Url(route.Id));
        var otherTenant = await factory.CreateClientFor(Guid.NewGuid()).GetAsync(Url(route.Id));
        var anonymous = await factory.CreateAnonymousClient().GetAsync(Url(route.Id));

        Assert.Equal(HttpStatusCode.NotFound, otherDriver.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherTenant.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await office.GetAsync(Url(route.Id))).StatusCode);
    }
}
