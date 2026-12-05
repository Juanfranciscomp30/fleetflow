using System.Net;
using System.Net.Http.Json;

using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Routes.Contracts.Passengers;
using FleetFlow.Modules.Routes.Contracts.Routes;

using Microsoft.AspNetCore.Mvc;

using static FleetFlow.Modules.Routes.IntegrationTests.RoutesTestData;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>Spec 026 · Pasajeros con movilidad reducida y vehículos adaptados (CA-2 a CA-6).</summary>
[Collection(RoutesApiCollection.Name)]
public sealed class AccessibilityTests(RoutesApiFactory factory)
{
    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();

    private static string PassengersUrl(Guid routeId) => $"/api/routes/{routeId}/passengers";

    [Fact]
    public async Task CA2_pasajero_dado_de_alta_con_silla_de_ruedas_sale_indicado_en_el_listado()
    {
        var office = factory.CreateClientFor(_tenantA);
        var route = await CreateRouteAsync(office, "Colegio – mañana");

        var created = await office.PostAsJsonAsync(PassengersUrl(route.Id),
            new SavePassengerRequest("Lucía Pérez", route.Stops[0].Id, NeedsWheelchairSpace: true));
        await AddPassengerAsync(office, route.Id, "Mario Gil", route.Stops[1].Id);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.True((await created.Content.ReadFromJsonAsync<PassengerDto>())!.NeedsWheelchairSpace);
        var list = await office.GetFromJsonAsync<List<PassengerDto>>(PassengersUrl(route.Id));
        Assert.Equal([("Lucía Pérez", true), ("Mario Gil", false)], list!.Select(p => (p.FullName, p.NeedsWheelchairSpace)));
    }

    [Fact]
    public async Task CA2_editar_un_pasajero_sin_indicar_la_silla_la_conserva()
    {
        var office = factory.CreateClientFor(_tenantA);
        var route = await CreateRouteAsync(office, "Colegio – tarde");
        var created = await office.PostAsJsonAsync(PassengersUrl(route.Id),
            new SavePassengerRequest("Lucía Pérez", route.Stops[0].Id, NeedsWheelchairSpace: true));
        var lucia = (await created.Content.ReadFromJsonAsync<PassengerDto>())!;

        var edit = await office.PutAsJsonAsync($"{PassengersUrl(route.Id)}/{lucia.Id}",
            new { fullName = "Lucía Pérez", stopId = route.Stops[1].Id });

        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.True((await edit.Content.ReadFromJsonAsync<PassengerDto>())!.NeedsWheelchairSpace);
    }

    [Fact]
    public async Task CA3_asignar_un_autocar_con_menos_plazas_de_silla_de_las_necesarias_devuelve_409_y_no_cambia_nada()
    {
        var office = factory.CreateClientFor(_tenantA);
        var route = await RouteWithWheelchairPassengersAsync(office, 2);
        var vehicle = await CreateVehicleAsync(office, wheelchairSpaces: 1);

        var response = await office.PutAsJsonAsync($"/api/routes/{route.Id}/assignment", new AssignRouteRequest(vehicle.Id, null));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("El vehículo tiene 1 plaza adaptada y la ruta necesita 2", problem!.Detail);
        var detail = await office.GetFromJsonAsync<RouteDto>($"/api/routes/{route.Id}");
        Assert.Null(detail!.VehicleId);
    }

    [Fact]
    public async Task CA4_asignar_un_autocar_con_plazas_de_silla_suficientes_se_guarda()
    {
        var office = factory.CreateClientFor(_tenantA);
        var route = await RouteWithWheelchairPassengersAsync(office, 2);
        var vehicle = await CreateVehicleAsync(office, wheelchairSpaces: 2);

        var response = await office.PutAsJsonAsync($"/api/routes/{route.Id}/assignment", new AssignRouteRequest(vehicle.Id, null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await office.GetFromJsonAsync<RouteDto>($"/api/routes/{route.Id}");
        Assert.Equal(vehicle.Id, detail!.VehicleId);
        Assert.False(detail.AccessibilityWarning);
    }

    [Fact]
    public async Task CA5_alta_de_un_pasajero_con_silla_que_ya_no_cabe_se_guarda_y_la_ruta_queda_avisada_hasta_cambiar_vehiculo_o_pasajero()
    {
        var office = factory.CreateClientFor(_tenantA);
        var route = await RouteWithWheelchairPassengersAsync(office, 1);
        var small = await CreateVehicleAsync(office, wheelchairSpaces: 1);
        await AssignAsync(office, route.Id, small.Id, null);
        Assert.False((await GetRouteAsync(office, route.Id)).AccessibilityWarning);

        var extra = await office.PostAsJsonAsync(PassengersUrl(route.Id),
            new SavePassengerRequest("Pablo Ruiz", route.Stops[1].Id, NeedsWheelchairSpace: true));

        Assert.Equal(HttpStatusCode.Created, extra.StatusCode);
        Assert.True((await GetRouteAsync(office, route.Id)).AccessibilityWarning);
        var summary = Assert.Single((await office.GetFromJsonAsync<List<RouteSummaryDto>>("/api/routes"))!);
        Assert.True(summary.AccessibilityWarning);

        // Cambiar el pasajero (ya no necesita plaza) quita el aviso...
        var pablo = (await extra.Content.ReadFromJsonAsync<PassengerDto>())!;
        var edit = await office.PutAsJsonAsync($"{PassengersUrl(route.Id)}/{pablo.Id}",
            new SavePassengerRequest("Pablo Ruiz", route.Stops[1].Id, NeedsWheelchairSpace: false));
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.False((await GetRouteAsync(office, route.Id)).AccessibilityWarning);

        // ...y si vuelve a necesitarla, cambiar el vehículo por uno que llega también.
        await office.PutAsJsonAsync($"{PassengersUrl(route.Id)}/{pablo.Id}",
            new SavePassengerRequest("Pablo Ruiz", route.Stops[1].Id, NeedsWheelchairSpace: true));
        Assert.True((await GetRouteAsync(office, route.Id)).AccessibilityWarning);
        var big = await CreateVehicleAsync(office, wheelchairSpaces: 2);
        await AssignAsync(office, route.Id, big.Id, null);
        Assert.False((await GetRouteAsync(office, route.Id)).AccessibilityWarning);
    }

    [Fact]
    public async Task CA6_otra_empresa_recibe_404_en_rutas_y_pasajeros_y_su_vehiculo_no_cuenta_como_adaptado()
    {
        var officeA = factory.CreateClientFor(_tenantA);
        var officeB = factory.CreateClientFor(_tenantB);
        var routeA = await RouteWithWheelchairPassengersAsync(officeA, 1);
        var passengerA = (await officeA.GetFromJsonAsync<List<PassengerDto>>(PassengersUrl(routeA.Id)))![0];
        var vehicleA = await CreateVehicleAsync(officeA, wheelchairSpaces: 2);

        Assert.Equal(HttpStatusCode.NotFound, (await officeB.GetAsync($"/api/routes/{routeA.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await officeB.GetAsync(PassengersUrl(routeA.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await officeB.PutAsJsonAsync($"{PassengersUrl(routeA.Id)}/{passengerA.Id}",
            new SavePassengerRequest("Otro", routeA.Stops[0].Id, NeedsWheelchairSpace: false))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await officeB.GetAsync($"/api/fleet/vehicles/{vehicleA.Id}")).StatusCode);

        // Una ruta de B que necesita plaza no puede usar el autocar adaptado de A: para B no existe (0 plazas).
        var routeB = await RouteWithWheelchairPassengersAsync(officeB, 1);
        var assign = await officeB.PutAsJsonAsync($"/api/routes/{routeB.Id}/assignment", new AssignRouteRequest(vehicleA.Id, null));
        Assert.Equal(HttpStatusCode.Conflict, assign.StatusCode);
    }

    private static async Task<RouteDto> RouteWithWheelchairPassengersAsync(HttpClient office, int count)
    {
        var route = await CreateRouteAsync(office, $"Educación especial {Guid.NewGuid():N}");
        for (var i = 0; i < count; i++)
        {
            var response = await office.PostAsJsonAsync(PassengersUrl(route.Id),
                new SavePassengerRequest($"Alumno {i + 1}", route.Stops[0].Id, NeedsWheelchairSpace: true));
            response.EnsureSuccessStatusCode();
        }

        await AddPassengerAsync(office, route.Id, "Alumno sin silla", route.Stops[1].Id);
        return route;
    }

    private static async Task<VehicleDto> CreateVehicleAsync(HttpClient office, int wheelchairSpaces)
    {
        var plate = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var response = await office.PostAsJsonAsync("/api/fleet/vehicles", new SaveVehicleRequest(plate, "Mercedes", "Sprinter", 19, wheelchairSpaces));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<VehicleDto>())!;
    }

    private static async Task<RouteDto> GetRouteAsync(HttpClient office, Guid routeId) =>
        (await office.GetFromJsonAsync<RouteDto>($"/api/routes/{routeId}"))!;
}