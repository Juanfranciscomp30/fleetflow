using System.Net;
using System.Net.Http.Json;
using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Contracts.Trips;
using static FleetFlow.Modules.Routes.IntegrationTests.RoutesTestData;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>Spec 006 · Viajes y registro de subida/bajada (CA-6 a CA-12).</summary>
[Collection(RoutesApiCollection.Name)]
public sealed class TripsEndpointsTests(RoutesApiFactory factory)
{
    private const string TripsUrl = "/api/routes/trips";

    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();
    private readonly Guid _driverId = Guid.NewGuid();
    private readonly Guid _vehicleId = Guid.NewGuid();

    [Fact]
    public async Task CA6_el_conductor_ve_solo_las_rutas_que_tiene_asignadas()
    {
        var office = factory.CreateClientFor(_tenantA);
        var mine = await CreateRouteAsync(office, "Mía");
        await CreateRouteAsync(office, "De otro");
        await AssignAsync(office, mine.Id, _vehicleId, _driverId);

        var routes = await Driver().GetFromJsonAsync<List<RouteDto>>("/api/routes/mine");

        var route = Assert.Single(routes!);
        Assert.Equal(mine.Id, route.Id);
        Assert.Equal(3, route.Stops.Count);
    }

    [Fact]
    public async Task CA7_el_conductor_asignado_inicia_un_viaje_con_los_pasajeros_pendientes()
    {
        var (route, _, _) = await RouteWithPassengersAsync();

        var response = await DriverStartAsync(Driver(), route.Id);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var trip = await response.Content.ReadFromJsonAsync<TripDto>();
        Assert.Equal((route.Id, "Colegio – mañana", _vehicleId, _driverId, TripStatuses.InProgress),
            (trip!.RouteId, trip.RouteName, trip.VehicleId, trip.DriverId, trip.Status));
        Assert.Null(trip.FinishedAt);
        Assert.Equal(["Lucía", "Mario"], trip.Passengers.Select(p => p.FullName));
        Assert.All(trip.Passengers, p => Assert.Equal(PassengerTripStates.Pending, p.State));
        Assert.Equal($"{TripsUrl}/{trip.Id}", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task CA7_no_se_puede_iniciar_un_segundo_viaje_ni_lo_inicia_otro_conductor()
    {
        var (route, _, _) = await RouteWithPassengersAsync();
        await StartAsync(Driver(), route.Id);

        var second = await DriverStartAsync(Driver(), route.Id);
        var otherDriver = await factory.CreateClientFor(_tenantA, TestRoles.Driver, Guid.NewGuid())
            .PostAsync($"/api/routes/{route.Id}/trips", null);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherDriver.StatusCode);
    }

    [Fact]
    public async Task CA8_registra_subida_y_bajada_y_rechaza_el_orden_incorrecto()
    {
        var (route, lucia, mario) = await RouteWithPassengersAsync();
        var driver = Driver();
        var trip = await StartAsync(driver, route.Id);

        var alightFirst = await RecordAsync(driver, trip.Id, mario, PassengerTripStates.Alighted);
        Assert.Equal(HttpStatusCode.Conflict, alightFirst.StatusCode);

        var board = await RecordAsync(driver, trip.Id, lucia, PassengerTripStates.Boarded);
        Assert.Equal(HttpStatusCode.OK, board.StatusCode);
        Assert.Equal(PassengerTripStates.Boarded, StateOf(await board.Content.ReadFromJsonAsync<TripDto>(), lucia));
        Assert.Equal(HttpStatusCode.Conflict, (await RecordAsync(driver, trip.Id, lucia, PassengerTripStates.Boarded)).StatusCode);

        var alight = await RecordAsync(driver, trip.Id, lucia, PassengerTripStates.Alighted);
        Assert.Equal(HttpStatusCode.OK, alight.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await RecordAsync(driver, trip.Id, lucia, PassengerTripStates.Boarded)).StatusCode);

        var detail = await driver.GetFromJsonAsync<TripDto>($"{TripsUrl}/{trip.Id}");
        Assert.Equal(PassengerTripStates.Alighted, StateOf(detail, lucia));
        Assert.Equal(PassengerTripStates.Pending, StateOf(detail, mario));
    }

    [Fact]
    public async Task CA8_pasajero_de_otra_ruta_devuelve_404_y_tipo_invalido_400()
    {
        var (route, lucia, _) = await RouteWithPassengersAsync();
        var office = factory.CreateClientFor(_tenantA);
        var other = await CreateRouteAsync(office, "Otra");
        var stranger = await AddPassengerAsync(office, other.Id, "Ajeno", other.Stops[0].Id);
        var trip = await StartAsync(Driver(), route.Id);

        var foreign = await RecordAsync(Driver(), trip.Id, stranger.Id, PassengerTripStates.Boarded);
        var invalid = await RecordAsync(Driver(), trip.Id, lucia, "Teleported");

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task CA9_finalizar_el_viaje_cierra_los_registros_y_permite_otro_viaje()
    {
        var (route, lucia, _) = await RouteWithPassengersAsync();
        var driver = Driver();
        var trip = await StartAsync(driver, route.Id);

        var finish = await driver.PostAsync($"{TripsUrl}/{trip.Id}/finish", null);

        Assert.Equal(HttpStatusCode.OK, finish.StatusCode);
        var finished = await finish.Content.ReadFromJsonAsync<TripDto>();
        Assert.Equal(TripStatuses.Finished, finished!.Status);
        Assert.NotNull(finished.FinishedAt);
        Assert.Equal(HttpStatusCode.Conflict, (await RecordAsync(driver, trip.Id, lucia, PassengerTripStates.Boarded)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await driver.PostAsync($"{TripsUrl}/{trip.Id}/finish", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await DriverStartAsync(driver, route.Id)).StatusCode);
    }

    [Fact]
    public async Task CA10_la_oficina_ve_los_viajes_en_curso_de_su_empresa_con_pasajeros_a_bordo()
    {
        var (route, lucia, _) = await RouteWithPassengersAsync();
        var office = factory.CreateClientFor(_tenantA);
        var finishedRoute = await CreateRouteAsync(office, "Terminada");
        var finished = await StartAsync(office, finishedRoute.Id);
        (await office.PostAsync($"{TripsUrl}/{finished.Id}/finish", null)).EnsureSuccessStatusCode();
        var officeB = factory.CreateClientFor(_tenantB);
        await StartAsync(officeB, (await CreateRouteAsync(officeB, "De B")).Id);

        var trip = await StartAsync(Driver(), route.Id);
        (await RecordAsync(Driver(), trip.Id, lucia, PassengerTripStates.Boarded)).EnsureSuccessStatusCode();

        var active = await office.GetFromJsonAsync<List<ActiveTripDto>>($"{TripsUrl}/active");

        var single = Assert.Single(active!);
        Assert.Equal((trip.Id, route.Id, "Colegio – mañana", _vehicleId, _driverId, 1),
            (single.Id, single.RouteId, single.RouteName, single.VehicleId, single.DriverId, single.PassengersOnBoard));
    }

    [Fact]
    public async Task CA11_otra_empresa_recibe_404_en_los_viajes_de_A()
    {
        var (route, lucia, _) = await RouteWithPassengersAsync();
        var trip = await StartAsync(Driver(), route.Id);
        var officeB = factory.CreateClientFor(_tenantB);

        Assert.Equal(HttpStatusCode.NotFound, (await officeB.GetAsync($"{TripsUrl}/{trip.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await RecordAsync(officeB, trip.Id, lucia, PassengerTripStates.Boarded)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await officeB.PostAsync($"{TripsUrl}/{trip.Id}/finish", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await officeB.PostAsync($"/api/routes/{route.Id}/trips", null)).StatusCode);
        Assert.Empty((await officeB.GetFromJsonAsync<List<ActiveTripDto>>($"{TripsUrl}/active"))!);

        var detail = await Driver().GetFromJsonAsync<TripDto>($"{TripsUrl}/{trip.Id}");
        Assert.Equal(TripStatuses.InProgress, detail!.Status);
        Assert.Equal(PassengerTripStates.Pending, StateOf(detail, lucia));
    }

    [Fact]
    public async Task CA11_otra_empresa_recibe_404_aunque_el_tipo_no_sea_valido()
    {
        var (route, lucia, _) = await RouteWithPassengersAsync();
        var trip = await StartAsync(Driver(), route.Id);

        var response = await RecordAsync(factory.CreateClientFor(_tenantB), trip.Id, lucia, "Teleported");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CA11_un_conductor_no_ve_el_viaje_de_otro_conductor()
    {
        var (route, _, _) = await RouteWithPassengersAsync();
        var trip = await StartAsync(Driver(), route.Id);

        var response = await factory.CreateClientFor(_tenantA, TestRoles.Driver, Guid.NewGuid()).GetAsync($"{TripsUrl}/{trip.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CA12_permisos_de_viajes()
    {
        var (route, lucia, _) = await RouteWithPassengersAsync();
        var anonymous = factory.CreateAnonymousClient();
        var admin = factory.CreateClientFor(_tenantA, TestRoles.Admin);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{TripsUrl}/active")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/routes/mine")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync($"/api/routes/{route.Id}/trips", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{TripsUrl}/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Driver().GetAsync($"{TripsUrl}/active")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.CreateClientFor(null, TestRoles.Driver).GetAsync("/api/routes/mine")).StatusCode);

        var trip = await StartAsync(admin, route.Id);
        Assert.Equal(HttpStatusCode.OK, (await RecordAsync(admin, trip.Id, lucia, PassengerTripStates.Boarded)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClientFor(_tenantA).PostAsync($"{TripsUrl}/{trip.Id}/finish", null)).StatusCode);
    }

    [Fact]
    public async Task CA3_no_se_puede_dar_de_baja_a_un_pasajero_que_va_a_bordo()
    {
        var (route, lucia, _) = await RouteWithPassengersAsync();
        var trip = await StartAsync(Driver(), route.Id);
        (await RecordAsync(Driver(), trip.Id, lucia, PassengerTripStates.Boarded)).EnsureSuccessStatusCode();
        var office = factory.CreateClientFor(_tenantA);

        var delete = await office.DeleteAsync($"/api/routes/{route.Id}/passengers/{lucia}");

        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RecordAsync(Driver(), trip.Id, lucia, PassengerTripStates.Alighted)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await office.DeleteAsync($"/api/routes/{route.Id}/passengers/{lucia}")).StatusCode);
    }

    [Fact]
    public async Task CA7_tras_reasignar_la_ruta_el_nuevo_conductor_opera_el_viaje_en_curso()
    {
        var (route, lucia, _) = await RouteWithPassengersAsync();
        var trip = await StartAsync(Driver(), route.Id);
        var newDriverId = Guid.NewGuid();
        await AssignAsync(factory.CreateClientFor(_tenantA), route.Id, _vehicleId, newDriverId);
        var newDriver = factory.CreateClientFor(_tenantA, TestRoles.Driver, newDriverId);

        Assert.Equal(HttpStatusCode.OK, (await newDriver.GetAsync($"{TripsUrl}/{trip.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RecordAsync(newDriver, trip.Id, lucia, PassengerTripStates.Boarded)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Driver().GetAsync($"{TripsUrl}/{trip.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Driver().PostAsync($"{TripsUrl}/{trip.Id}/finish", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await newDriver.PostAsync($"{TripsUrl}/{trip.Id}/finish", null)).StatusCode);
    }

    [Fact]
    public async Task CA8_subidas_simultaneas_del_mismo_pasajero_se_registran_una_vez()
    {
        var (route, lucia, _) = await RouteWithPassengersAsync();
        var trip = await StartAsync(Driver(), route.Id);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => RecordAsync(Driver(), trip.Id, lucia, PassengerTripStates.Boarded)));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        var alighted = await RecordAsync(Driver(), trip.Id, lucia, PassengerTripStates.Alighted);
        Assert.Equal(PassengerTripStates.Alighted, StateOf(await alighted.Content.ReadFromJsonAsync<TripDto>(), lucia));
    }

    [Fact]
    public async Task CA9_el_viaje_finalizado_conserva_sus_pasajeros_aunque_cambie_la_ruta()
    {
        var (route, lucia, mario) = await RouteWithPassengersAsync();
        var office = factory.CreateClientFor(_tenantA);
        var trip = await StartAsync(Driver(), route.Id);
        (await RecordAsync(Driver(), trip.Id, lucia, PassengerTripStates.Boarded)).EnsureSuccessStatusCode();
        (await RecordAsync(Driver(), trip.Id, lucia, PassengerTripStates.Alighted)).EnsureSuccessStatusCode();
        (await office.PostAsync($"{TripsUrl}/{trip.Id}/finish", null)).EnsureSuccessStatusCode();

        (await office.DeleteAsync($"/api/routes/{route.Id}/passengers/{lucia}")).EnsureSuccessStatusCode();
        await AddPassengerAsync(office, route.Id, "Pedro", route.Stops[0].Id);

        var detail = await office.GetFromJsonAsync<TripDto>($"{TripsUrl}/{trip.Id}");
        Assert.Equal([("Lucía", PassengerTripStates.Alighted), ("Mario", PassengerTripStates.Pending)],
            detail!.Passengers.Select(p => (p.FullName, p.State)));
        Assert.Equal(mario, detail.Passengers[1].PassengerId);
    }

    [Fact]
    public async Task CA9_no_se_puede_dar_de_baja_una_ruta_con_un_viaje_en_curso()
    {
        var (route, _, _) = await RouteWithPassengersAsync();
        var trip = await StartAsync(Driver(), route.Id);
        var office = factory.CreateClientFor(_tenantA);

        Assert.Equal(HttpStatusCode.Conflict, (await office.DeleteAsync($"/api/routes/{route.Id}")).StatusCode);
        (await office.PostAsync($"{TripsUrl}/{trip.Id}/finish", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await office.DeleteAsync($"/api/routes/{route.Id}")).StatusCode);
    }

    private HttpClient Driver() => factory.CreateClientFor(_tenantA, TestRoles.Driver, _driverId);

    /// <summary>Ruta de A con vehículo, conductor y dos pasajeros (Lucía en la parada 1 y Mario en la 2).</summary>
    private async Task<(RouteDto Route, Guid Lucia, Guid Mario)> RouteWithPassengersAsync()
    {
        var office = factory.CreateClientFor(_tenantA);
        var route = await CreateRouteAsync(office, "Colegio – mañana");
        await AssignAsync(office, route.Id, _vehicleId, _driverId);
        var mario = await AddPassengerAsync(office, route.Id, "Mario", route.Stops[1].Id);
        var lucia = await AddPassengerAsync(office, route.Id, "Lucía", route.Stops[0].Id);
        return (route, lucia.Id, mario.Id);
    }

    private static async Task<TripDto> StartAsync(HttpClient client, Guid routeId)
    {
        // Spec 023: el conductor envía la revisión de salida (en OK); la oficina puede iniciar sin ella.
        var response = await client.PostAsJsonAsync($"/api/routes/{routeId}/trips", AllOk());
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TripDto>())!;
    }

    private static Task<HttpResponseMessage> RecordAsync(HttpClient client, Guid tripId, Guid passengerId, string kind) =>
        client.PostAsJsonAsync($"{TripsUrl}/{tripId}/boardings", new RecordBoardingRequest(passengerId, kind));

    private static string StateOf(TripDto? trip, Guid passengerId) =>
        trip!.Passengers.Single(p => p.PassengerId == passengerId).State;
}
