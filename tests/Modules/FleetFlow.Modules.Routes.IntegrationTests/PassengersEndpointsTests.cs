using System.Net;
using System.Net.Http.Json;
using FleetFlow.Modules.Routes.Contracts.Passengers;
using FleetFlow.Modules.Routes.Contracts.Routes;
using Microsoft.AspNetCore.Mvc;
using static FleetFlow.Modules.Routes.IntegrationTests.RoutesTestData;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>Spec 006 · Pasajeros por parada (CA-1 a CA-5).</summary>
[Collection(RoutesApiCollection.Name)]
public sealed class PassengersEndpointsTests(RoutesApiFactory factory)
{
    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();

    private static string Url(Guid routeId) => $"/api/routes/{routeId}/passengers";

    [Fact]
    public async Task CA1_alta_de_pasajero_en_una_parada_devuelve_201_con_su_parada()
    {
        var office = factory.CreateClientFor(_tenantA);
        var route = await CreateRouteAsync(office, "Colegio – mañana");
        var stop = route.Stops[1];

        var response = await office.PostAsJsonAsync(Url(route.Id), new SavePassengerRequest("Lucía Pérez", stop.Id));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var passenger = await response.Content.ReadFromJsonAsync<PassengerDto>();
        Assert.NotEqual(Guid.Empty, passenger!.Id);
        Assert.Equal((route.Id, "Lucía Pérez", stop.Id, 2, "Estación"),
            (passenger.RouteId, passenger.FullName, passenger.StopId, passenger.StopOrder, passenger.StopName));
    }

    [Fact]
    public async Task CA2_pasajero_sin_nombre_o_con_parada_de_otra_ruta_devuelve_400_y_no_crea_nada()
    {
        var office = factory.CreateClientFor(_tenantA);
        var route = await CreateRouteAsync(office, "Ruta 1");
        var other = await CreateRouteAsync(office, "Ruta 2");

        var noName = await office.PostAsJsonAsync(Url(route.Id), new SavePassengerRequest(" ", route.Stops[0].Id));
        var foreignStop = await office.PostAsJsonAsync(Url(route.Id), new SavePassengerRequest("Lucía", other.Stops[0].Id));

        Assert.Equal(HttpStatusCode.BadRequest, noName.StatusCode);
        Assert.Equal(["FullName"], (await noName.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors.Keys);
        Assert.Equal(HttpStatusCode.BadRequest, foreignStop.StatusCode);
        Assert.Equal(["StopId"], (await foreignStop.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors.Keys);
        Assert.Empty((await office.GetFromJsonAsync<List<PassengerDto>>(Url(route.Id)))!);
    }

    [Fact]
    public async Task CA3_listado_ordenado_por_parada_y_nombre_edicion_y_baja()
    {
        var office = factory.CreateClientFor(_tenantA);
        var route = await CreateRouteAsync(office, "Colegio – mañana");
        await AddPassengerAsync(office, route.Id, "Zoe", route.Stops[0].Id);
        var mario = await AddPassengerAsync(office, route.Id, "Mario", route.Stops[2].Id);
        var ana = await AddPassengerAsync(office, route.Id, "Ana", route.Stops[0].Id);

        var list = await office.GetFromJsonAsync<List<PassengerDto>>(Url(route.Id));
        Assert.Equal(["Ana", "Zoe", "Mario"], list!.Select(p => p.FullName));

        var edit = await office.PutAsJsonAsync($"{Url(route.Id)}/{mario.Id}", new SavePassengerRequest("Mario Gil", route.Stops[1].Id));
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        var delete = await office.DeleteAsync($"{Url(route.Id)}/{ana.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        list = await office.GetFromJsonAsync<List<PassengerDto>>(Url(route.Id));
        Assert.Equal([("Zoe", 1), ("Mario Gil", 2)], list!.Select(p => (p.FullName, p.StopOrder)));
    }

    [Fact]
    public async Task CA4_no_se_puede_quitar_de_la_ruta_una_parada_con_pasajeros()
    {
        var office = factory.CreateClientFor(_tenantA);
        var route = await CreateRouteAsync(office, "Colegio – mañana");
        await AddPassengerAsync(office, route.Id, "Lucía", route.Stops[1].Id);

        var response = await office.PutAsJsonAsync($"/api/routes/{route.Id}", new SaveRouteRequest(
            "Colegio – mañana",
            [Plaza with { Id = route.Stops[0].Id }, Colegio with { Id = route.Stops[2].Id }]));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var detail = await office.GetFromJsonAsync<RouteDto>($"/api/routes/{route.Id}");
        Assert.Equal(3, detail!.Stops.Count);
    }

    [Fact]
    public async Task CA4_quitar_una_parada_y_dar_de_alta_en_ella_a_la_vez_no_deja_pasajeros_huerfanos()
    {
        var office = factory.CreateClientFor(_tenantA);
        for (var round = 0; round < 5; round++)
        {
            var route = await CreateRouteAsync(office, $"Carrera {round}");
            var removed = route.Stops[1];

            await Task.WhenAll(
                office.PutAsJsonAsync($"/api/routes/{route.Id}", new SaveRouteRequest(
                    route.Name,
                    [Plaza with { Id = route.Stops[0].Id }, Colegio with { Id = route.Stops[2].Id }])),
                office.PostAsJsonAsync(Url(route.Id), new SavePassengerRequest("Lucía", removed.Id)));

            var list = await office.GetAsync(Url(route.Id));
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
            var stops = (await office.GetFromJsonAsync<RouteDto>($"/api/routes/{route.Id}"))!.Stops.Select(s => s.Id).ToHashSet();
            Assert.All((await list.Content.ReadFromJsonAsync<List<PassengerDto>>())!, p => Assert.Contains(p.StopId, stops));
        }
    }

    [Fact]
    public async Task CA5_otra_empresa_recibe_404_en_los_pasajeros_de_A()
    {
        var office = factory.CreateClientFor(_tenantA);
        var route = await CreateRouteAsync(office, "Colegio – mañana");
        var passenger = await AddPassengerAsync(office, route.Id, "Lucía", route.Stops[0].Id);
        var clientB = factory.CreateClientFor(_tenantB);

        Assert.Equal(HttpStatusCode.NotFound, (await clientB.GetAsync(Url(route.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await clientB.PostAsJsonAsync(Url(route.Id), new SavePassengerRequest("Intruso", route.Stops[0].Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await clientB.PutAsJsonAsync($"{Url(route.Id)}/{passenger.Id}", new SavePassengerRequest("X", route.Stops[0].Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.DeleteAsync($"{Url(route.Id)}/{passenger.Id}")).StatusCode);
        Assert.Equal(["Lucía"], (await office.GetFromJsonAsync<List<PassengerDto>>(Url(route.Id)))!.Select(p => p.FullName));
    }

    [Fact]
    public async Task CA5_conductor_recibe_403_y_anonimo_401_en_pasajeros()
    {
        var url = Url(Guid.NewGuid());

        var driver = await factory.CreateClientFor(_tenantA, TestRoles.Driver).GetAsync(url);
        var anonymous = await factory.CreateAnonymousClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.Forbidden, driver.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }
}
