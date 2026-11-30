using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FleetFlow.DemoSeed;
using FleetFlow.IntegrationTests.Infrastructure;
using FleetFlow.Modules.Billing.Contracts.Customers;
using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Routes.Contracts.Passengers;
using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Contracts.Trips;

namespace FleetFlow.IntegrationTests.DemoSeed;

public sealed class DemoSeedTests(FleetFlowApiFactory factory) : IClassFixture<FleetFlowApiFactory>
{
    private const string Password = "Demo2026!";

    [Fact]
    public async Task CA1_Crea_la_empresa_y_su_administrador()
    {
        var client = await SeedAndLoginAsync();

        var me = await client.GetFromJsonAsync<JsonElement>("/api/me");

        Assert.Equal("Autocares Demo S.L.", me.GetProperty("companyName").GetString());
        Assert.Equal("Admin", me.GetProperty("role").GetString());
    }

    [Fact]
    public async Task CA2_Crea_los_usuarios_de_oficina_y_conductor()
    {
        var client = await SeedAndLoginAsync();

        var users = await client.GetFromJsonAsync<List<JsonElement>>("/api/users");

        Assert.Equal(["Admin", "Driver", "Office"], users!.Select(u => u.GetProperty("role").GetString()!).Order().ToArray());
    }

    [Fact]
    public async Task CA3_Crea_los_4_autocares()
    {
        var client = await SeedAndLoginAsync();

        var vehicles = await client.GetFromJsonAsync<List<VehicleDto>>("/api/fleet/vehicles");

        Assert.Equal(["1234KLM", "3456NPR", "5678LMN", "9012MNP"], vehicles!.Select(v => v.Plate).Order().ToArray());
    }

    [Fact]
    public async Task CA4_Crea_3_incidencias_en_estados_distintos()
    {
        var client = await SeedAndLoginAsync();

        var incidents = await client.GetFromJsonAsync<List<IncidentSummaryDto>>("/api/incidents");

        Assert.Equal(3, incidents!.Count);
        Assert.Equal(
            [IncidentStatus.Open, IncidentStatus.InProgress, IncidentStatus.Resolved],
            incidents.Select(i => i.Status).Order().ToArray());
        Assert.All(incidents, i => Assert.NotNull(i.VehicleId));
    }

    [Fact]
    public async Task CA5_Crea_el_perfil_de_facturacion_y_2_clientes_con_tarifa()
    {
        var client = await SeedAndLoginAsync();

        var profile = await client.GetAsync("/api/billing/profile");
        var customers = await client.GetFromJsonAsync<List<CustomerDto>>("/api/billing/customers");

        Assert.True(profile.IsSuccessStatusCode);
        Assert.Equal(2, customers!.Count);
        Assert.All(customers, c => Assert.NotEmpty(c.Tariffs));
    }

    [Fact]
    public async Task CA6_Se_puede_ejecutar_varias_veces_sin_duplicar()
    {
        await SeedAndLoginAsync();
        var client = await SeedAndLoginAsync();

        Assert.Equal(3, (await client.GetFromJsonAsync<List<JsonElement>>("/api/users"))!.Count);
        Assert.Equal(4, (await client.GetFromJsonAsync<List<VehicleDto>>("/api/fleet/vehicles"))!.Count);
        Assert.Equal(3, (await client.GetFromJsonAsync<List<IncidentSummaryDto>>("/api/incidents"))!.Count);
        Assert.Equal(2, (await client.GetFromJsonAsync<List<CustomerDto>>("/api/billing/customers"))!.Count);
        var routes = (await client.GetFromJsonAsync<List<RouteSummaryDto>>("/api/routes"))!;
        Assert.Equal(2, routes.Count);
        foreach (var route in routes)
        {
            var passengers = await client.GetFromJsonAsync<List<PassengerDto>>($"/api/routes/{route.Id}/passengers");
            Assert.Equal(route.Name.StartsWith("Colegio") ? 9 : 4, passengers!.Count);
        }

        Assert.Single((await client.GetFromJsonAsync<List<ActiveTripDto>>("/api/routes/trips/active"))!);
    }

    [Fact]
    public async Task CA7_Crea_2_rutas_con_paradas_y_la_escolar_asignada()
    {
        var client = await SeedAndLoginAsync();

        var routes = await client.GetFromJsonAsync<List<RouteSummaryDto>>("/api/routes");
        var vehicles = await client.GetFromJsonAsync<List<VehicleDto>>("/api/fleet/vehicles");
        var users = await client.GetFromJsonAsync<List<JsonElement>>("/api/users");

        Assert.Equal(2, routes!.Count);
        var school = Assert.Single(routes, r => r.Name == "Colegio San José – mañana");
        var workers = Assert.Single(routes, r => r.Name == "Polígono Las Torres – turno de mañana");
        Assert.Equal(4, school.StopCount);
        Assert.Equal(3, workers.StopCount);
        Assert.Equal(vehicles!.Single(v => v.Plate == "1234KLM").Id, school.VehicleId);
        Assert.Equal(users!.Single(u => u.GetProperty("role").GetString() == "Driver").GetProperty("id").GetGuid(), school.DriverId);
        Assert.Equal(vehicles!.Single(v => v.Plate == "5678LMN").Id, workers.VehicleId);
    }

    [Fact]
    public async Task CA8_Crea_pasajeros_en_las_paradas_de_cada_ruta()
    {
        var client = await SeedAndLoginAsync();
        var routes = await client.GetFromJsonAsync<List<RouteSummaryDto>>("/api/routes");

        var school = await client.GetFromJsonAsync<List<PassengerDto>>($"/api/routes/{routes!.Single(r => r.Name.StartsWith("Colegio")).Id}/passengers");
        var workers = await client.GetFromJsonAsync<List<PassengerDto>>($"/api/routes/{routes!.Single(r => r.Name.StartsWith("Polígono")).Id}/passengers");

        Assert.Equal(9, school!.Count);
        Assert.Equal([1, 2, 3], school.Select(p => p.StopOrder).Distinct().Order().ToArray());
        Assert.Equal(4, workers!.Count);
        Assert.Equal([1, 2], workers.Select(p => p.StopOrder).Distinct().Order().ToArray());
    }

    [Fact]
    public async Task CA9_Deja_un_viaje_en_curso_en_la_ruta_escolar_con_pasajeros_a_bordo()
    {
        var client = await SeedAndLoginAsync();

        var active = await client.GetFromJsonAsync<List<ActiveTripDto>>("/api/routes/trips/active");

        var trip = Assert.Single(active!);
        Assert.Equal("Colegio San José – mañana", trip.RouteName);
        Assert.Equal(3, trip.PassengersOnBoard);
        Assert.NotNull(trip.VehicleId);
    }

    /// <summary>Ejecuta el cargador (idempotente) y devuelve un cliente autenticado como el admin de demo.</summary>
    private async Task<HttpClient> SeedAndLoginAsync()
    {
        await new DemoDataSeeder(factory.CreateClient(), Password).SeedAsync();

        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email = DemoDataSeeder.AdminEmail, password = Password });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
