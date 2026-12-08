using System.Net;
using System.Net.Http.Json;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Contracts.Trips;
using static FleetFlow.Modules.Routes.IntegrationTests.RoutesTestData;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>Spec 015 · Viaje en curso de una ruta para la pantalla del conductor (CA-1, CA-2). Spec 027 · posición para su mapa (CA-1).</summary>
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

        var started = await (await DriverStartAsync(driver, route.Id)).Content.ReadFromJsonAsync<TripDto>();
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

    [Fact]
    public async Task CA1_spec027_el_viaje_en_curso_trae_la_ultima_posicion()
    {
        var office = factory.CreateClientFor(_tenantA);
        var route = await CreateRouteAsync(office, "Colegio – posición");
        await AssignAsync(office, route.Id, Guid.NewGuid(), _driverId);
        var driver = factory.CreateClientFor(_tenantA, TestRoles.Driver, _driverId);
        var trip = await (await DriverStartAsync(driver, route.Id)).Content.ReadFromJsonAsync<TripDto>();

        var before = await driver.GetFromJsonAsync<TripDto>(Url(route.Id));
        Assert.Equal((null, null, null, null), (before!.Latitude, before.Longitude, before.PositionAt, before.PositionSource));

        var at = DateTimeOffset.UtcNow;
        (await driver.PostAsJsonAsync($"/api/routes/trips/{trip!.Id}/position", new DevicePositionRequest(route.Stops[0].Latitude, route.Stops[0].Longitude, 10, at)))
            .EnsureSuccessStatusCode();

        var current = await driver.GetFromJsonAsync<TripDto>(Url(route.Id));
        Assert.Equal((route.Stops[0].Latitude, route.Stops[0].Longitude, PositionSources.Device),
            (current!.Latitude, current.Longitude, current.PositionSource));
        Assert.InRange((current.PositionAt!.Value - at).Duration(), TimeSpan.Zero, TimeSpan.FromMilliseconds(1));
    }
}
