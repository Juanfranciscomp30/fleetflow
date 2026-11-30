using System.Net;
using System.Net.Http.Json;
using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Incidents.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace FleetFlow.Modules.Incidents.IntegrationTests;

/// <summary>Spec 005 · casos límite añadidos tras la revisión de código de la PR #6.</summary>
[Collection(IncidentsApiCollection.Name)]
public sealed class IncidentsEdgeCaseTests(IncidentsApiFactory factory)
{
    private const string Url = "/api/incidents";
    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();

    [Fact]
    public async Task CA7_dos_cambios_de_estado_simultaneos_no_se_pisan()
    {
        var office = factory.CreateClientFor(_tenantA);
        var incident = await ReportAsync(office);

        var responses = await Task.WhenAll(
            ChangeStatusAsync(factory.CreateClientFor(_tenantA), incident.Id, IncidentStatus.InProgress),
            ChangeStatusAsync(factory.CreateClientFor(_tenantA), incident.Id, IncidentStatus.Closed));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        var detail = await office.GetFromJsonAsync<IncidentDto>($"{Url}/{incident.Id}");
        Assert.Single(detail!.History);
    }

    [Fact]
    public async Task CA9_al_conductor_no_se_le_ofrecen_transiciones()
    {
        var driver = factory.CreateClientFor(_tenantA, TestRoles.Driver, userId: "driver-1");
        var created = await ReportAsync(driver);

        var detail = await driver.GetFromJsonAsync<IncidentDto>($"{Url}/{created.Id}");

        Assert.Empty(created.AllowedTransitions);
        Assert.Empty(detail!.AllowedTransitions);
        Assert.NotEmpty((await factory.CreateClientFor(_tenantA).GetFromJsonAsync<IncidentDto>($"{Url}/{created.Id}"))!.AllowedTransitions);
    }

    [Fact]
    public async Task CA1_el_conductor_puede_listar_los_vehiculos_de_su_empresa_para_reportar()
    {
        var plate = $"T{Guid.NewGuid():N}"[..10].ToUpperInvariant();
        (await factory.CreateClientFor(_tenantA).PostAsJsonAsync("/api/fleet/vehicles", new SaveVehicleRequest(plate, "Irizar", "i6", 55)))
            .EnsureSuccessStatusCode();
        (await factory.CreateClientFor(_tenantB).PostAsJsonAsync("/api/fleet/vehicles", new SaveVehicleRequest(plate, "Irizar", "i6", 55)))
            .EnsureSuccessStatusCode();
        var driver = factory.CreateClientFor(_tenantA, TestRoles.Driver);

        var vehicles = await driver.GetFromJsonAsync<List<VehicleDto>>($"{Url}/vehicles");

        Assert.Equal([plate], vehicles!.Select(v => v.Plate));
    }

    [Fact]
    public async Task CA2_un_id_vacio_no_cuenta_como_vehiculo_ni_ruta()
    {
        var response = await factory.CreateClientFor(_tenantA).PostAsJsonAsync(
            Url, new ReportIncidentRequest(IncidentType.Delay, "Retraso", null, Guid.Empty, Guid.Empty));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["VehicleId"], problem!.Errors.Keys);
    }

    [Fact]
    public async Task CA2_el_vehiculo_ajeno_se_informa_junto_con_los_demas_errores()
    {
        var response = await factory.CreateClientFor(_tenantA).PostAsJsonAsync(
            Url, new ReportIncidentRequest(IncidentType.Breakdown, " ", null, Guid.NewGuid(), null));

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equivalent(new[] { "Title", "VehicleId" }, problem!.Errors.Keys, strict: true);
    }

    private static async Task<IncidentDto> ReportAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync(Url, new ReportIncidentRequest(IncidentType.Delay, "Retraso", null, null, Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<IncidentDto>())!;
    }

    private static Task<HttpResponseMessage> ChangeStatusAsync(HttpClient client, Guid id, IncidentStatus status) =>
        client.PostAsJsonAsync($"{Url}/{id}/status", new ChangeIncidentStatusRequest(status, null));
}
