using System.Net;
using System.Net.Http.Json;

using FleetFlow.Modules.Fleet.Contracts.Vehicles;

using Microsoft.AspNetCore.Mvc;

namespace FleetFlow.Modules.Fleet.IntegrationTests;

/// <summary>Spec 026 · Plazas de silla de ruedas en el vehículo (CA-1 y la parte de Fleet de CA-6).</summary>
[Collection(FleetApiCollection.Name)]
public sealed class WheelchairSpacesTests(FleetApiFactory factory)
{
    private const string Url = "/api/fleet/vehicles";

    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();

    [Fact]
    public async Task CA1_alta_con_2_plazas_de_silla_las_devuelve_en_el_detalle()
    {
        var client = factory.CreateClientFor(_tenantA);

        var response = await client.PostAsJsonAsync(Url, new SaveVehicleRequest("1234ABC", "Mercedes", "Tourismo", 55, WheelchairSpaces: 2));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<VehicleDto>();
        var detail = await client.GetFromJsonAsync<VehicleDto>($"{Url}/{created!.Id}");
        Assert.Equal(2, detail!.WheelchairSpaces);
    }

    [Fact]
    public async Task CA1_sin_indicarlas_el_vehiculo_tiene_0_plazas_de_silla_y_la_edicion_las_cambia()
    {
        var client = factory.CreateClientFor(_tenantA);
        var response = await client.PostAsJsonAsync(Url, new { plate = "5678DEF", brand = "Irizar", model = "i6", seats = 50 });
        var created = await response.Content.ReadFromJsonAsync<VehicleDto>();
        Assert.Equal(0, created!.WheelchairSpaces);

        var edit = await client.PutAsJsonAsync($"{Url}/{created.Id}", new SaveVehicleRequest("5678DEF", "Irizar", "i6", 50, WheelchairSpaces: 3));

        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        var detail = await client.GetFromJsonAsync<VehicleDto>($"{Url}/{created.Id}");
        Assert.Equal(3, detail!.WheelchairSpaces);
    }

    [Theory]
    [InlineData(11)]
    [InlineData(-1)]
    public async Task CA1_plazas_de_silla_fuera_de_0_a_10_devuelven_400(int wheelchairSpaces)
    {
        var client = factory.CreateClientFor(_tenantA);

        var response = await client.PostAsJsonAsync(Url, new SaveVehicleRequest("9999XYZ", "Mercedes", "Tourismo", 55, wheelchairSpaces));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["WheelchairSpaces"], problem!.Errors.Keys);
        Assert.Empty((await client.GetFromJsonAsync<List<VehicleDto>>(Url))!);
    }

    [Fact]
    public async Task CA6_otra_empresa_recibe_404_en_el_vehiculo_adaptado()
    {
        var clientA = factory.CreateClientFor(_tenantA);
        var clientB = factory.CreateClientFor(_tenantB);
        var created = await (await clientA.PostAsJsonAsync(Url, new SaveVehicleRequest("4321CBA", "Mercedes", "Tourismo", 55, 2)))
            .Content.ReadFromJsonAsync<VehicleDto>();

        Assert.Equal(HttpStatusCode.NotFound, (await clientB.GetAsync($"{Url}/{created!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await clientB.PutAsJsonAsync($"{Url}/{created.Id}", new SaveVehicleRequest("4321CBA", "Mercedes", "Tourismo", 55, 0))).StatusCode);
    }
}