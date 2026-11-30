using System.Net;
using System.Net.Http.Json;
using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using Microsoft.AspNetCore.Mvc;

namespace FleetFlow.Modules.Fleet.IntegrationTests;

/// <summary>Spec 002 · CRUD de vehículos por empresa. Un test (o teoría) por criterio de aceptación.</summary>
[Collection(FleetApiCollection.Name)]
public sealed class VehiclesEndpointsTests(FleetApiFactory factory)
{
    private const string Url = "/api/fleet/vehicles";

    // Cada test usa empresas nuevas: comparten base de datos pero no datos.
    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();

    [Fact]
    public async Task CA1_alta_de_un_vehiculo_devuelve_201_con_matricula_normalizada_y_location()
    {
        var client = factory.CreateClientFor(_tenantA);

        var response = await client.PostAsJsonAsync(Url, new SaveVehicleRequest("1234-abc", "Mercedes", "Tourismo", 55));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<VehicleDto>();
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal("1234ABC", created.Plate);
        Assert.Equal("Mercedes", created.Brand);
        Assert.Equal("Tourismo", created.Model);
        Assert.Equal(55, created.Seats);
        Assert.Equal($"{Url}/{created.Id}", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task CA2_alta_con_datos_invalidos_devuelve_400_con_un_error_por_campo_y_no_crea_nada()
    {
        var client = factory.CreateClientFor(_tenantA);

        var response = await client.PostAsJsonAsync(Url, new SaveVehicleRequest("", " ", null, 0));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equivalent(new[] { "Plate", "Brand", "Model", "Seats" }, problem.Errors.Keys, strict: true);
        Assert.Empty(await ListAsync(client));
    }

    [Theory]
    [InlineData("12", "Mercedes", "Tourismo", 55, "Plate")]
    [InlineData("1234ABC", "Mercedes", "Tourismo", 91, "Seats")]
    [InlineData("1234 ABC!", "Mercedes", "Tourismo", 55, "Plate")]
    public async Task CA2_alta_con_un_campo_fuera_de_rango_devuelve_400_para_ese_campo(
        string plate, string brand, string model, int seats, string invalidField)
    {
        var client = factory.CreateClientFor(_tenantA);

        var response = await client.PostAsJsonAsync(Url, new SaveVehicleRequest(plate, brand, model, seats));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal([invalidField], problem!.Errors.Keys);
    }

    [Fact]
    public async Task CA3_listado_devuelve_solo_los_activos_de_la_empresa_ordenados_por_matricula()
    {
        var client = factory.CreateClientFor(_tenantA);
        await CreateAsync(client, "9999ZZZ");
        await CreateAsync(client, "1111AAA");
        var deleted = await CreateAsync(client, "5555MMM");
        (await client.DeleteAsync($"{Url}/{deleted.Id}")).EnsureSuccessStatusCode();

        var vehicles = await ListAsync(client);

        Assert.Equal(["1111AAA", "9999ZZZ"], vehicles.Select(v => v.Plate));
    }

    [Fact]
    public async Task CA4_edicion_devuelve_200_con_los_datos_nuevos_y_persiste()
    {
        var client = factory.CreateClientFor(_tenantA);
        var vehicle = await CreateAsync(client, "1234ABC");

        var response = await client.PutAsJsonAsync($"{Url}/{vehicle.Id}", new SaveVehicleRequest("1234ABC", "Volvo", "9700", 60));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expected = vehicle with { Brand = "Volvo", Model = "9700", Seats = 60 };
        Assert.Equal(expected, await response.Content.ReadFromJsonAsync<VehicleDto>());
        Assert.Equal(expected, await client.GetFromJsonAsync<VehicleDto>($"{Url}/{vehicle.Id}"));
    }

    [Fact]
    public async Task CA5_baja_devuelve_204_y_el_vehiculo_desaparece_del_listado_y_del_detalle()
    {
        var client = factory.CreateClientFor(_tenantA);
        var vehicle = await CreateAsync(client, "1234ABC");

        var response = await client.DeleteAsync($"{Url}/{vehicle.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await ListAsync(client));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Url}/{vehicle.Id}")).StatusCode);
    }

    [Fact]
    public async Task CA6_matricula_repetida_en_la_misma_empresa_devuelve_409_en_alta_y_en_edicion()
    {
        var client = factory.CreateClientFor(_tenantA);
        await CreateAsync(client, "1234ABC");
        var other = await CreateAsync(client, "5678DEF");

        var create = await client.PostAsJsonAsync(Url, new SaveVehicleRequest("1234 abc", "Iveco", "Magelys", 50));
        var update = await client.PutAsJsonAsync($"{Url}/{other.Id}", new SaveVehicleRequest("1234 abc", "Iveco", "Magelys", 50));

        Assert.Equal(HttpStatusCode.Conflict, create.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, update.StatusCode);
        Assert.Equal(other, await client.GetFromJsonAsync<VehicleDto>($"{Url}/{other.Id}"));
        Assert.Equal(2, (await ListAsync(client)).Count);
    }

    [Fact]
    public async Task CA7_la_misma_matricula_en_otra_empresa_si_se_permite()
    {
        await CreateAsync(factory.CreateClientFor(_tenantA), "1234ABC");

        var response = await factory.CreateClientFor(_tenantB)
            .PostAsJsonAsync(Url, new SaveVehicleRequest("1234ABC", "Iveco", "Magelys", 50));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task CA8_una_matricula_dada_de_baja_se_puede_reutilizar()
    {
        var client = factory.CreateClientFor(_tenantA);
        var old = await CreateAsync(client, "1234ABC");
        (await client.DeleteAsync($"{Url}/{old.Id}")).EnsureSuccessStatusCode();

        var response = await client.PostAsJsonAsync(Url, new SaveVehicleRequest("1234ABC", "Iveco", "Magelys", 50));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task CA9_una_empresa_no_ve_ni_modifica_los_vehiculos_de_otra()
    {
        var clientA = factory.CreateClientFor(_tenantA);
        var clientB = factory.CreateClientFor(_tenantB);
        var vehicleA = await CreateAsync(clientA, "1234ABC");

        var get = await clientB.GetAsync($"{Url}/{vehicleA.Id}");
        var put = await clientB.PutAsJsonAsync($"{Url}/{vehicleA.Id}", new SaveVehicleRequest("6666XXX", "Hack", "Hack", 1));
        var delete = await clientB.DeleteAsync($"{Url}/{vehicleA.Id}");

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Empty(await ListAsync(clientB));
        Assert.Equal(vehicleA, await clientA.GetFromJsonAsync<VehicleDto>($"{Url}/{vehicleA.Id}"));
    }

    [Fact]
    public async Task CA10_el_tenantId_enviado_por_el_cliente_se_ignora()
    {
        var clientA = factory.CreateClientFor(_tenantA);

        var response = await clientA.PostAsJsonAsync(Url, new
        {
            tenantId = _tenantB,
            plate = "1234ABC",
            brand = "Mercedes",
            model = "Tourismo",
            seats = 55,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single(await ListAsync(clientA));
        Assert.Empty(await ListAsync(factory.CreateClientFor(_tenantB)));
    }

    public static TheoryData<string, string> AllEndpoints => new()
    {
        { "GET", Url },
        { "GET", $"{Url}/{Guid.NewGuid()}" },
        { "POST", Url },
        { "PUT", $"{Url}/{Guid.NewGuid()}" },
        { "DELETE", $"{Url}/{Guid.NewGuid()}" },
    };

    [Theory]
    [MemberData(nameof(AllEndpoints))]
    public async Task CA11_sin_autenticar_devuelve_401(string method, string url)
    {
        var response = await SendAsync(factory.CreateAnonymousClient(), method, url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(AllEndpoints))]
    public async Task CA11_rol_conductor_devuelve_403(string method, string url)
    {
        var response = await SendAsync(factory.CreateClientFor(_tenantA, role: TestRoles.Driver), method, url);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(AllEndpoints))]
    public async Task CA11_usuario_sin_tenant_id_devuelve_403(string method, string url)
    {
        var response = await SendAsync(factory.CreateClientFor(tenantId: null, role: TestRoles.Admin), method, url);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(AllEndpoints))]
    public async Task CA11_sin_autenticar_devuelve_401_con_la_autenticacion_real_de_la_api(string method, string url)
    {
        var response = await SendAsync(factory.CreateClientWithRealAuth(), method, url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("acme")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task CA11_tenant_id_que_no_es_un_guid_valido_devuelve_403(string tenantId)
    {
        var client = factory.CreateClientFor(tenantId: null, role: TestRoles.Office);
        client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, tenantId);

        var get = await client.GetAsync(Url);
        var post = await client.PostAsJsonAsync(Url, new SaveVehicleRequest("1234ABC", "Mercedes", "Tourismo", 55));

        Assert.Equal(HttpStatusCode.Forbidden, get.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, post.StatusCode);
    }

    [Fact]
    public async Task CA11_rol_admin_tiene_acceso()
    {
        var response = await factory.CreateClientFor(_tenantA, role: TestRoles.Admin).GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<VehicleDto> CreateAsync(HttpClient client, string plate)
    {
        var response = await client.PostAsJsonAsync(Url, new SaveVehicleRequest(plate, "Mercedes", "Tourismo", 55));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<VehicleDto>())!;
    }

    private static async Task<List<VehicleDto>> ListAsync(HttpClient client)
    {
        var response = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<VehicleDto>>())!;
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new SaveVehicleRequest("1234ABC", "Mercedes", "Tourismo", 55));
        }

        return client.SendAsync(request);
    }
}
