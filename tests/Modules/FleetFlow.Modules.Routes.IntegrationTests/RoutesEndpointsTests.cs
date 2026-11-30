using System.Net;
using System.Net.Http.Json;
using FleetFlow.Modules.Routes.Contracts.Routes;
using Microsoft.AspNetCore.Mvc;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>Spec 003 · Rutas con paradas ordenadas y asignación. Un test (o teoría) por criterio de aceptación.</summary>
[Collection(RoutesApiCollection.Name)]
public sealed class RoutesEndpointsTests(RoutesApiFactory factory)
{
    private const string Url = "/api/routes";

    // Cada test usa empresas nuevas: comparten base de datos pero no datos.
    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();

    private static readonly SaveStopRequest Plaza = new("Plaza Mayor", 40.4155, -3.7074, new TimeOnly(7, 45));
    private static readonly SaveStopRequest Estacion = new("Estación", 40.4065, -3.6895, new TimeOnly(7, 55));
    private static readonly SaveStopRequest Colegio = new("Colegio San José", 40.4300, -3.6800, new TimeOnly(8, 10));

    [Fact]
    public async Task CA1_alta_de_ruta_devuelve_201_con_paradas_numeradas_en_orden_y_location()
    {
        var client = factory.CreateClientFor(_tenantA);

        var response = await client.PostAsJsonAsync(Url, new SaveRouteRequest("Colegio – mañana", [Plaza, Estacion, Colegio]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var route = await response.Content.ReadFromJsonAsync<RouteDto>();
        Assert.NotNull(route);
        Assert.NotEqual(Guid.Empty, route.Id);
        Assert.Equal("Colegio – mañana", route.Name);
        Assert.Null(route.VehicleId);
        Assert.Null(route.DriverId);
        Assert.Equal([1, 2, 3], route.Stops.Select(s => s.Order));
        Assert.Equal(["Plaza Mayor", "Estación", "Colegio San José"], route.Stops.Select(s => s.Name));
        Assert.Equal(40.4155, route.Stops[0].Latitude);
        Assert.Equal(-3.7074, route.Stops[0].Longitude);
        Assert.Equal(new TimeOnly(7, 45), route.Stops[0].ScheduledTime);
        Assert.All(route.Stops, s => Assert.NotEqual(Guid.Empty, s.Id));
        Assert.Equal($"{Url}/{route.Id}", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task CA2_alta_sin_nombre_y_con_una_sola_parada_devuelve_400_por_campo_y_no_crea_nada()
    {
        var client = factory.CreateClientFor(_tenantA);

        var response = await client.PostAsJsonAsync(Url, new SaveRouteRequest(" ", [Plaza]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equivalent(new[] { "Name", "Stops" }, problem!.Errors.Keys, strict: true);
        Assert.Empty(await ListAsync(client));
    }

    [Fact]
    public async Task CA2_paradas_sin_nombre_o_con_coordenadas_fuera_de_rango_devuelven_400_por_parada()
    {
        var client = factory.CreateClientFor(_tenantA);

        var response = await client.PostAsJsonAsync(Url, new SaveRouteRequest(
            "Ruta",
            [new SaveStopRequest("", 40, -3), new SaveStopRequest("B", 91, -181)]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equivalent(
            new[] { "Stops[0].Name", "Stops[1].Latitude", "Stops[1].Longitude" },
            problem!.Errors.Keys,
            strict: true);
    }

    [Fact]
    public async Task CA2_paradas_sin_coordenadas_devuelven_400_y_no_se_guardan_en_0_0()
    {
        var client = factory.CreateClientFor(_tenantA);
        var body = new { name = "Ruta", stops = new object[] { new { name = "A" }, new { name = "B", latitude = 40.4 } } };

        var response = await client.PostAsJsonAsync(Url, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equivalent(
            new[] { "Stops[0].Latitude", "Stops[0].Longitude", "Stops[1].Longitude" },
            problem!.Errors.Keys,
            strict: true);
    }

    [Fact]
    public async Task CA2_ruta_sin_lista_de_paradas_devuelve_400()
    {
        var client = factory.CreateClientFor(_tenantA);

        var response = await client.PostAsJsonAsync(Url, new SaveRouteRequest("Ruta", null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["Stops"], problem!.Errors.Keys);
    }

    [Fact]
    public async Task CA3_listado_devuelve_solo_las_activas_ordenadas_por_nombre_con_numero_de_paradas()
    {
        var client = factory.CreateClientFor(_tenantA);
        await CreateAsync(client, "Trabajadores – tarde", Plaza, Estacion);
        await CreateAsync(client, "Colegio – mañana", Plaza, Estacion, Colegio);
        var deleted = await CreateAsync(client, "Excursión", Plaza, Colegio);
        (await client.DeleteAsync($"{Url}/{deleted.Id}")).EnsureSuccessStatusCode();

        var routes = await ListAsync(client);

        Assert.Equal(["Colegio – mañana", "Trabajadores – tarde"], routes.Select(r => r.Name));
        Assert.Equal([3, 2], routes.Select(r => r.StopCount));
    }

    [Fact]
    public async Task CA4_edicion_renombra_y_reordena_las_paradas_conservando_sus_ids()
    {
        var client = factory.CreateClientFor(_tenantA);
        var route = await CreateAsync(client, "Colegio – mañana", Plaza, Estacion, Colegio);
        var p1 = route.Stops[0];
        var p3 = route.Stops[2];

        var response = await client.PutAsJsonAsync($"{Url}/{route.Id}", new SaveRouteRequest(
            "Colegio – mañana (nueva)",
            [Colegio with { Id = p3.Id }, Plaza with { Id = p1.Id }]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await client.GetFromJsonAsync<RouteDto>($"{Url}/{route.Id}");
        Assert.Equal("Colegio – mañana (nueva)", detail!.Name);
        Assert.Equal([(p3.Id, 1, "Colegio San José"), (p1.Id, 2, "Plaza Mayor")], detail.Stops.Select(s => (s.Id, s.Order, s.Name)));
    }

    [Fact]
    public async Task CA4_ediciones_simultaneas_de_la_misma_ruta_dan_200_o_409_nunca_500()
    {
        var client = factory.CreateClientFor(_tenantA);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var route = await CreateAsync(client, $"Concurrente {attempt}", Plaza, Estacion, Colegio);
            var edit = new SaveRouteRequest(route.Name, [Plaza with { Id = route.Stops[0].Id }, Colegio with { Id = route.Stops[2].Id }]);

            var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => client.PutAsJsonAsync($"{Url}/{route.Id}", edit)));

            Assert.All(responses, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
            Assert.Contains(responses, r => r.StatusCode == HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task CA4_editar_con_una_version_antigua_devuelve_409_y_no_pisa_el_cambio_anterior()
    {
        var client = factory.CreateClientFor(_tenantA);
        var route = await CreateAsync(client, "Colegio – mañana", Plaza, Estacion, Colegio);

        var first = await client.PutAsJsonAsync($"{Url}/{route.Id}", new SaveRouteRequest("Primera edición", [Plaza, Colegio], route.Version));
        var stale = await client.PutAsJsonAsync($"{Url}/{route.Id}", new SaveRouteRequest("Edición atrasada", [Plaza, Estacion], route.Version));
        var staleAssign = await client.PutAsJsonAsync($"{Url}/{route.Id}/assignment", new AssignRouteRequest(Guid.NewGuid(), null, route.Version));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, staleAssign.StatusCode);
        var detail = await client.GetFromJsonAsync<RouteDto>($"{Url}/{route.Id}");
        Assert.Equal("Primera edición", detail!.Name);
        Assert.Null(detail.VehicleId);
        Assert.NotEqual(route.Version, detail.Version);
    }

    [Fact]
    public async Task CA5_baja_simultanea_a_una_edicion_da_204_200_o_409_nunca_500()
    {
        var client = factory.CreateClientFor(_tenantA);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var route = await CreateAsync(client, $"Baja concurrente {attempt}", Plaza, Colegio);

            var responses = await Task.WhenAll(
                client.PutAsJsonAsync($"{Url}/{route.Id}", new SaveRouteRequest($"Editada {attempt}", [Plaza, Colegio])),
                client.DeleteAsync($"{Url}/{route.Id}"),
                client.PutAsJsonAsync($"{Url}/{route.Id}/assignment", new AssignRouteRequest(Guid.NewGuid(), null)));

            Assert.All(responses, r => Assert.Contains(
                r.StatusCode,
                new[] { HttpStatusCode.OK, HttpStatusCode.NoContent, HttpStatusCode.Conflict, HttpStatusCode.NotFound }));
        }
    }

    [Fact]
    public async Task CA5_baja_devuelve_204_y_la_ruta_desaparece()
    {
        var client = factory.CreateClientFor(_tenantA);
        var route = await CreateAsync(client, "Colegio – mañana", Plaza, Colegio);

        var response = await client.DeleteAsync($"{Url}/{route.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await ListAsync(client));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Url}/{route.Id}")).StatusCode);
    }

    [Fact]
    public async Task CA6_nombre_repetido_en_la_empresa_devuelve_409_en_alta_y_en_edicion()
    {
        var client = factory.CreateClientFor(_tenantA);
        await CreateAsync(client, "Colegio – mañana", Plaza, Colegio);
        var other = await CreateAsync(client, "Otra", Plaza, Colegio);

        var create = await client.PostAsJsonAsync(Url, new SaveRouteRequest("colegio – MAÑANA", [Plaza, Colegio]));
        var rename = await client.PutAsJsonAsync($"{Url}/{other.Id}", new SaveRouteRequest("COLEGIO – mañana", [Plaza, Colegio]));

        Assert.Equal(HttpStatusCode.Conflict, create.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, rename.StatusCode);
        Assert.Equal(["Colegio – mañana", "Otra"], (await ListAsync(client)).Select(r => r.Name));
    }

    [Fact]
    public async Task CA6_el_mismo_nombre_en_otra_empresa_si_se_permite()
    {
        await CreateAsync(factory.CreateClientFor(_tenantA), "Colegio – mañana", Plaza, Colegio);

        var response = await factory.CreateClientFor(_tenantB)
            .PostAsJsonAsync(Url, new SaveRouteRequest("Colegio – mañana", [Plaza, Colegio]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task CA7_asignar_y_quitar_vehiculo_y_conductor()
    {
        var client = factory.CreateClientFor(_tenantA);
        var route = await CreateAsync(client, "Colegio – mañana", Plaza, Colegio);
        var vehicleId = Guid.NewGuid();
        var driverId = Guid.NewGuid();

        var assign = await client.PutAsJsonAsync($"{Url}/{route.Id}/assignment", new AssignRouteRequest(vehicleId, driverId));

        Assert.Equal(HttpStatusCode.OK, assign.StatusCode);
        var assigned = await assign.Content.ReadFromJsonAsync<RouteDto>();
        Assert.Equal((vehicleId, driverId), (assigned!.VehicleId, assigned.DriverId));
        var detail = await client.GetFromJsonAsync<RouteDto>($"{Url}/{route.Id}");
        Assert.Equal((vehicleId, driverId), (detail!.VehicleId, detail.DriverId));
        var summary = Assert.Single(await ListAsync(client));
        Assert.Equal((vehicleId, driverId), (summary.VehicleId, summary.DriverId));

        var clear = await client.PutAsJsonAsync($"{Url}/{route.Id}/assignment", new AssignRouteRequest(null, null));

        Assert.Equal(HttpStatusCode.OK, clear.StatusCode);
        var cleared = await client.GetFromJsonAsync<RouteDto>($"{Url}/{route.Id}");
        Assert.Equal((null, null), (cleared!.VehicleId, cleared.DriverId));
    }

    [Fact]
    public async Task CA7_asignar_un_id_vacio_devuelve_400()
    {
        var client = factory.CreateClientFor(_tenantA);
        var route = await CreateAsync(client, "Colegio – mañana", Plaza, Colegio);

        var response = await client.PutAsJsonAsync($"{Url}/{route.Id}/assignment", new AssignRouteRequest(Guid.Empty, Guid.Empty));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equivalent(new[] { "VehicleId", "DriverId" }, problem!.Errors.Keys, strict: true);
    }

    [Fact]
    public async Task CA8_otra_empresa_no_ve_ni_modifica_las_rutas_de_A()
    {
        var clientA = factory.CreateClientFor(_tenantA);
        var clientB = factory.CreateClientFor(_tenantB);
        var route = await CreateAsync(clientA, "Colegio – mañana", Plaza, Colegio);

        var get = await clientB.GetAsync($"{Url}/{route.Id}");
        var put = await clientB.PutAsJsonAsync($"{Url}/{route.Id}", new SaveRouteRequest("Robada", [Plaza, Colegio]));
        var assign = await clientB.PutAsJsonAsync($"{Url}/{route.Id}/assignment", new AssignRouteRequest(Guid.NewGuid(), null));
        var delete = await clientB.DeleteAsync($"{Url}/{route.Id}");

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, assign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Empty(await ListAsync(clientB));
        Assert.Equal(route, await clientA.GetFromJsonAsync<RouteDto>($"{Url}/{route.Id}"), RouteComparer.Instance);
    }

    [Fact]
    public async Task CA9_el_tenantId_enviado_por_el_cliente_se_ignora()
    {
        var clientA = factory.CreateClientFor(_tenantA);
        var body = new
        {
            tenantId = _tenantB,
            name = "Colegio – mañana",
            stops = new[] { Plaza, Colegio },
        };

        var response = await clientA.PostAsJsonAsync(Url, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single(await ListAsync(clientA));
        Assert.Empty(await ListAsync(factory.CreateClientFor(_tenantB)));
    }

    public static TheoryData<string, string> Endpoints => new()
    {
        { "GET", Url },
        { "GET", $"{Url}/{Guid.NewGuid()}" },
        { "POST", Url },
        { "PUT", $"{Url}/{Guid.NewGuid()}" },
        { "DELETE", $"{Url}/{Guid.NewGuid()}" },
        { "PUT", $"{Url}/{Guid.NewGuid()}/assignment" },
    };

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task CA10_sin_autenticar_devuelve_401(string method, string url)
    {
        var response = await factory.CreateAnonymousClient().SendAsync(BuildRequest(method, url));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task CA10_conductor_o_usuario_sin_empresa_reciben_403(string method, string url)
    {
        var driver = await factory.CreateClientFor(_tenantA, TestRoles.Driver).SendAsync(BuildRequest(method, url));
        var noTenant = await factory.CreateClientFor(null, TestRoles.Admin).SendAsync(BuildRequest(method, url));

        Assert.Equal(HttpStatusCode.Forbidden, driver.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, noTenant.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task CA10_un_tenant_id_que_no_es_un_guid_recibe_403(string method, string url)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, TestRoles.Office);
        client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "no-es-un-guid");

        var response = await client.SendAsync(BuildRequest(method, url));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CA10_admin_tambien_gestiona_rutas()
    {
        var response = await factory.CreateClientFor(_tenantA, TestRoles.Admin)
            .PostAsJsonAsync(Url, new SaveRouteRequest("Colegio – mañana", [Plaza, Colegio]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static HttpRequestMessage BuildRequest(string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new SaveRouteRequest("Ruta", [Plaza, Colegio]));
        }

        return request;
    }

    private static async Task<RouteDto> CreateAsync(HttpClient client, string name, params SaveStopRequest[] stops)
    {
        var response = await client.PostAsJsonAsync(Url, new SaveRouteRequest(name, stops));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RouteDto>())!;
    }

    private static async Task<IReadOnlyList<RouteSummaryDto>> ListAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<RouteSummaryDto>>(Url))!;

    /// <summary>Los records con listas no se comparan por valor: se compara campo a campo.</summary>
    private sealed class RouteComparer : IEqualityComparer<RouteDto?>
    {
        public static readonly RouteComparer Instance = new();

        public bool Equals(RouteDto? x, RouteDto? y) =>
            x is not null && y is not null
            && (x.Id, x.Name, x.VehicleId, x.DriverId, x.Version) == (y.Id, y.Name, y.VehicleId, y.DriverId, y.Version)
            && x.Stops.SequenceEqual(y.Stops);

        public int GetHashCode(RouteDto? obj) => obj?.Id.GetHashCode() ?? 0;
    }
}
