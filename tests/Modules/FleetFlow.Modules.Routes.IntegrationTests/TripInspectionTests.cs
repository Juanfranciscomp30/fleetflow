using System.Net;
using System.Net.Http.Json;
using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Contracts.Trips;
using Microsoft.AspNetCore.Mvc;
using static FleetFlow.Modules.Routes.IntegrationTests.RoutesTestData;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>Spec 023 · Revisión de salida del conductor (CA-1 a CA-7; CA-8 está en los tests de Angular).</summary>
[Collection(RoutesApiCollection.Name)]
public sealed class TripInspectionTests(RoutesApiFactory factory)
{
    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();
    private readonly Guid _driverId = Guid.NewGuid();
    private readonly Guid _vehicleId = Guid.NewGuid();

    private static string StartUrl(Guid routeId) => $"/api/routes/{routeId}/trips";

    private static string InspectionUrl(Guid tripId) => $"/api/routes/trips/{tripId}/inspection";

    [Fact]
    public async Task CA1_revision_correcta_inicia_el_viaje_guarda_la_revision_y_no_crea_incidencia()
    {
        var route = await AssignedRouteAsync("Colegio – mañana");

        var response = await Driver().PostAsJsonAsync(StartUrl(route.Id), AllOk());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var trip = (await response.Content.ReadFromJsonAsync<TripDto>())!;
        Assert.Equal((TripStatuses.InProgress, TripInspectionStates.Ok), (trip.Status, trip.InspectionStatus));

        var inspection = await Driver().GetFromJsonAsync<TripInspectionDto>(InspectionUrl(trip.Id));
        Assert.Equal(8, inspection!.Items.Count);
        Assert.All(inspection.Items, i => Assert.True(i.Ok));
        Assert.False(inspection.HasFailures);

        // Da tiempo de sobra al Outbox (200 ms) antes de comprobar que no hay incidencia de esta ruta.
        await Task.Delay(TimeSpan.FromSeconds(2));
        Assert.Empty(await IncidentsOfRouteAsync(route.Id));
    }

    [Fact]
    public async Task CA2_sin_revision_con_puntos_repetidos_o_incompleta_devuelve_400_y_no_inicia_el_viaje()
    {
        var route = await AssignedRouteAsync("Colegio – tarde");
        var all = AllOk().Inspection!.Items!;
        var repeated = new StartTripRequest(new TripInspectionRequest([.. all.Take(7), all[0]]));
        var incomplete = new StartTripRequest(new TripInspectionRequest([.. all.Take(7)]));
        var unknown = new StartTripRequest(new TripInspectionRequest([.. all.Take(7), new InspectionItemRequest("wipers", true)]));

        var withoutBody = await Driver().PostAsync(StartUrl(route.Id), null);
        var withoutInspection = await Driver().PostAsJsonAsync(StartUrl(route.Id), new StartTripRequest(null));
        var withRepeated = await Driver().PostAsJsonAsync(StartUrl(route.Id), repeated);
        var withSeven = await Driver().PostAsJsonAsync(StartUrl(route.Id), incomplete);
        var withUnknown = await Driver().PostAsJsonAsync(StartUrl(route.Id), unknown);

        Assert.All(
            new[] { withoutBody, withoutInspection, withRepeated, withSeven, withUnknown },
            r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        Assert.Equal(HttpStatusCode.NotFound, (await Driver().GetAsync($"/api/routes/{route.Id}/trips/current")).StatusCode);
    }

    [Fact]
    public async Task CA3_punto_con_fallo_sin_nota_devuelve_400_con_error_en_ese_punto()
    {
        var route = await AssignedRouteAsync("Fábrica");

        var withoutNote = await Driver().PostAsJsonAsync(StartUrl(route.Id), WithFailures((InspectionItems.Brakes, "  ")));
        var longNote = await Driver().PostAsJsonAsync(StartUrl(route.Id), WithFailures((InspectionItems.Brakes, new string('x', 201))));

        Assert.Equal(HttpStatusCode.BadRequest, withoutNote.StatusCode);
        var problem = await withoutNote.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        var brakesIndex = InspectionItems.All.ToList().FindIndex(i => i.Key == InspectionItems.Brakes);
        Assert.Equal([$"Inspection.Items[{brakesIndex}].Note"], problem!.Errors.Keys);
        Assert.Equal(HttpStatusCode.BadRequest, longNote.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Driver().GetAsync($"/api/routes/{route.Id}/trips/current")).StatusCode);
    }

    [Fact]
    public async Task CA4_un_fallo_inicia_el_viaje_y_crea_una_incidencia_de_averia_por_outbox()
    {
        var route = await AssignedRouteAsync("Excursión");

        var response = await Driver().PostAsJsonAsync(StartUrl(route.Id), WithFailures((InspectionItems.Tires, "rueda trasera baja")));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var trip = (await response.Content.ReadFromJsonAsync<TripDto>())!;
        Assert.Equal((TripStatuses.InProgress, TripInspectionStates.WithFailures), (trip.Status, trip.InspectionStatus));

        var summary = await WaitForIncidentAsync(route.Id);
        Assert.Equal((IncidentType.Breakdown, IncidentStatus.Open, (Guid?)_vehicleId, (Guid?)route.Id),
            (summary.Type, summary.Status, summary.VehicleId, summary.RouteId));
        Assert.Contains("Neumáticos", summary.Title, StringComparison.Ordinal);
        var incident = await Office().GetFromJsonAsync<IncidentDto>($"/api/incidents/{summary.Id}");
        Assert.Contains("rueda trasera baja", incident!.Description, StringComparison.Ordinal);

        // Una sola incidencia por revisión (el consumidor es idempotente).
        await Task.Delay(TimeSpan.FromSeconds(1));
        Assert.Single(await IncidentsOfRouteAsync(route.Id));
    }

    [Theory]
    [InlineData(TestRoles.Admin)]
    [InlineData(TestRoles.Office)]
    public async Task CA5_admin_u_oficina_inician_sin_revision_y_el_detalle_lo_indica(string role)
    {
        var route = await AssignedRouteAsync($"Ruta de {role}");
        var manager = factory.CreateClientFor(_tenantA, role);

        var response = await manager.PostAsync(StartUrl(route.Id), null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var trip = (await response.Content.ReadFromJsonAsync<TripDto>())!;
        var detail = await manager.GetFromJsonAsync<TripDto>($"/api/routes/trips/{trip.Id}");
        Assert.Equal(TripInspectionStates.None, detail!.InspectionStatus);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync(InspectionUrl(trip.Id))).StatusCode);
    }

    [Fact]
    public async Task CA6_la_oficina_consulta_la_revision_con_los_8_puntos_quien_y_cuando()
    {
        var route = await AssignedRouteAsync("Polígono");
        var before = DateTimeOffset.UtcNow.AddMinutes(-1);
        var trip = (await (await Driver().PostAsJsonAsync(StartUrl(route.Id), WithFailures((InspectionItems.Mirrors, "retrovisor rayado"))))
            .Content.ReadFromJsonAsync<TripDto>())!;

        var inspection = await Office().GetFromJsonAsync<TripInspectionDto>(InspectionUrl(trip.Id));

        Assert.Equal((trip.Id, _driverId, (Guid?)_vehicleId, true), (inspection!.TripId, inspection.DriverId, inspection.VehicleId, inspection.HasFailures));
        Assert.InRange(inspection.SubmittedAt, before, DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.Equal(InspectionItems.All.Select(i => (i.Key, i.Label)), inspection.Items.Select(i => (i.Key, i.Label)));
        var mirrors = Assert.Single(inspection.Items, i => !i.Ok);
        Assert.Equal((InspectionItems.Mirrors, "retrovisor rayado"), (mirrors.Key, mirrors.Note));

        var items = await Driver().GetFromJsonAsync<List<InspectionItemDefinitionDto>>("/api/routes/inspection-items");
        Assert.Equal(InspectionItems.All, items);
    }

    [Fact]
    public async Task CA7_otra_empresa_y_otro_conductor_reciben_404_en_la_revision()
    {
        var route = await AssignedRouteAsync("Aislada");
        var trip = (await (await Driver().PostAsJsonAsync(StartUrl(route.Id), AllOk())).Content.ReadFromJsonAsync<TripDto>())!;

        var otherTenant = await factory.CreateClientFor(_tenantB).GetAsync(InspectionUrl(trip.Id));
        var otherDriver = await factory.CreateClientFor(_tenantA, TestRoles.Driver, Guid.NewGuid()).GetAsync(InspectionUrl(trip.Id));
        var anonymous = await factory.CreateAnonymousClient().GetAsync(InspectionUrl(trip.Id));

        Assert.Equal(HttpStatusCode.NotFound, otherTenant.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherDriver.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Driver().GetAsync(InspectionUrl(trip.Id))).StatusCode);
    }

    private HttpClient Driver() => factory.CreateClientFor(_tenantA, TestRoles.Driver, _driverId);

    private HttpClient Office() => factory.CreateClientFor(_tenantA);

    private async Task<RouteDto> AssignedRouteAsync(string name)
    {
        var office = Office();
        var route = await CreateRouteAsync(office, name);
        await AssignAsync(office, route.Id, _vehicleId, _driverId);
        return route;
    }

    private async Task<List<IncidentSummaryDto>> IncidentsOfRouteAsync(Guid routeId) =>
        (await Office().GetFromJsonAsync<List<IncidentSummaryDto>>("/api/incidents"))!.Where(i => i.RouteId == routeId).ToList();

    private async Task<IncidentSummaryDto> WaitForIncidentAsync(Guid routeId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if ((await IncidentsOfRouteAsync(routeId)).FirstOrDefault() is { } found)
            {
                return found;
            }

            await Task.Delay(200);
        }

        throw new Xunit.Sdk.XunitException("No se creó ninguna incidencia de la revisión en 15 s.");
    }
}
