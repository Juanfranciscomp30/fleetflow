using System.Net;
using System.Net.Http.Json;

using FleetFlow.Modules.Fleet.Contracts.Documents;
using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Routes.Contracts.Routes;

using Microsoft.AspNetCore.Mvc;

using Npgsql;

using static FleetFlow.Modules.Routes.IntegrationTests.RoutesTestData;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>
/// Spec 028 (decisión sobre la 022) · Un autocar con un documento caducado no puede trabajar: ni salir ni asignarse (CA-1 a CA-4).
/// </summary>
[Collection(RoutesApiCollection.Name)]
public sealed class ExpiredDocumentsBlockTests(RoutesApiFactory factory)
{
    private const string BlockedTitle = "Documentación caducada";

    private static readonly TimeZoneInfo Madrid = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _driverId = Guid.NewGuid();

    private static DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Madrid).DateTime);

    [Fact]
    public async Task CA1_el_conductor_no_puede_iniciar_el_viaje_con_la_itv_del_autocar_caducada()
    {
        var (route, vehicle) = await AssignedRouteAsync();
        await AddDocumentAsync(vehicle.Id, null, ComplianceDocumentType.Itv, Today.AddDays(-1));

        var response = await DriverStartAsync(Driver(), route.Id);

        await AssertBlockedAsync(response, vehicle.Plate, "ITV", Today.AddDays(-1));
        Assert.Equal(0L, await TripCountAsync(route.Id));
    }

    [Fact]
    public async Task CA1_la_oficina_tampoco_puede_iniciar_el_viaje_con_el_seguro_caducado()
    {
        var (route, vehicle) = await AssignedRouteAsync();
        await AddDocumentAsync(vehicle.Id, null, ComplianceDocumentType.Insurance, Today.AddDays(-10));

        var response = await Office().PostAsync($"/api/routes/{route.Id}/trips", null);

        await AssertBlockedAsync(response, vehicle.Plate, "seguro", Today.AddDays(-10));
        Assert.Equal(0L, await TripCountAsync(route.Id));
    }

    [Fact]
    public async Task CA2_un_documento_que_caduca_hoy_o_uno_caducado_del_conductor_no_bloquean()
    {
        var (route, vehicle) = await AssignedRouteAsync();
        await AddDocumentAsync(vehicle.Id, null, ComplianceDocumentType.Itv, Today);
        await AddDocumentAsync(null, _driverId, ComplianceDocumentType.Cap, Today.AddDays(-5));

        var response = await DriverStartAsync(Driver(), route.Id);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task CA2_renovar_el_documento_caducado_desbloquea_la_salida()
    {
        var (route, vehicle) = await AssignedRouteAsync();
        var itv = await AddDocumentAsync(vehicle.Id, null, ComplianceDocumentType.Itv, Today.AddDays(-1));
        Assert.Equal(HttpStatusCode.Conflict, (await DriverStartAsync(Driver(), route.Id)).StatusCode);

        var renewed = await Office().PutAsJsonAsync($"/api/fleet/documents/{itv.Id}",
            new SaveComplianceDocumentRequest(ComplianceDocumentType.Itv, vehicle.Id, null, null, Today.AddYears(1)));
        Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await DriverStartAsync(Driver(), route.Id)).StatusCode);
    }

    [Fact]
    public async Task CA3_no_se_asigna_a_una_ruta_un_autocar_con_un_documento_caducado()
    {
        var office = Office();
        var route = await CreateRouteAsync(office, $"Ruta {Guid.NewGuid():N}"[..20]);
        var vehicle = await CreateVehicleAsync();
        await AddDocumentAsync(vehicle.Id, null, ComplianceDocumentType.Tachograph, Today.AddDays(-2));

        var response = await office.PutAsJsonAsync($"/api/routes/{route.Id}/assignment", new AssignRouteRequest(vehicle.Id, null));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>())!;
        Assert.Equal(BlockedTitle, problem.Title);
        Assert.Contains($"El autocar {vehicle.Plate} no se puede asignar", problem.Detail, StringComparison.Ordinal);
        Assert.Contains("tacógrafo", problem.Detail, StringComparison.Ordinal);
        Assert.Null((await office.GetFromJsonAsync<RouteDto>($"/api/routes/{route.Id}"))!.VehicleId);
    }

    [Fact]
    public async Task CA3_reasignar_el_mismo_autocar_para_cambiar_el_conductor_si_se_guarda()
    {
        var (route, vehicle) = await AssignedRouteAsync();
        await AddDocumentAsync(vehicle.Id, null, ComplianceDocumentType.Itv, Today.AddDays(-1));
        var otherDriver = Guid.NewGuid();

        var response = await Office().PutAsJsonAsync($"/api/routes/{route.Id}/assignment", new AssignRouteRequest(vehicle.Id, otherDriver));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(otherDriver, (await response.Content.ReadFromJsonAsync<RouteDto>())!.DriverId);
    }

    [Fact]
    public async Task CA4_los_documentos_de_otra_empresa_no_cuentan_y_sus_rutas_siguen_dando_404()
    {
        var (route, vehicle) = await AssignedRouteAsync();
        var officeB = factory.CreateClientFor(Guid.NewGuid());

        // B no puede poner un documento caducado al autocar de A (para B no existe)...
        var foreign = await officeB.PostAsJsonAsync("/api/fleet/documents",
            new SaveComplianceDocumentRequest(ComplianceDocumentType.Itv, vehicle.Id, null, null, Today.AddDays(-1)));
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);

        // ...ni iniciar el viaje de A.
        Assert.Equal(HttpStatusCode.NotFound, (await officeB.PostAsync($"/api/routes/{route.Id}/trips", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await DriverStartAsync(Driver(), route.Id)).StatusCode);
    }

    private HttpClient Office() => factory.CreateClientFor(_tenantA);

    private HttpClient Driver() => factory.CreateClientFor(_tenantA, TestRoles.Driver, _driverId);

    private async Task<(RouteDto Route, VehicleDto Vehicle)> AssignedRouteAsync()
    {
        var office = Office();
        var route = await CreateRouteAsync(office, $"Ruta {Guid.NewGuid():N}"[..20]);
        var vehicle = await CreateVehicleAsync();
        await AssignAsync(office, route.Id, vehicle.Id, _driverId);
        return (route, vehicle);
    }

    private async Task<VehicleDto> CreateVehicleAsync()
    {
        var plate = $"D{Guid.NewGuid():N}"[..10].ToUpperInvariant();
        var response = await Office().PostAsJsonAsync("/api/fleet/vehicles", new SaveVehicleRequest(plate, "Irizar", "i6", 55));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<VehicleDto>())!;
    }

    private async Task<ComplianceDocumentDto> AddDocumentAsync(Guid? vehicleId, Guid? driverUserId, ComplianceDocumentType type, DateOnly expiresOn)
    {
        if (driverUserId is not null)
        {
            // Fleet comprueba que el titular es un conductor de la empresa (Tenants); en estos tests no hay usuarios reales.
            await InsertDriverDocumentAsync(driverUserId.Value, type, expiresOn);
            return null!;
        }

        var response = await Office().PostAsJsonAsync("/api/fleet/documents",
            new SaveComplianceDocumentRequest(type, vehicleId, null, null, expiresOn));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ComplianceDocumentDto>())!;
    }

    private async Task InsertDriverDocumentAsync(Guid driverUserId, ComplianceDocumentType type, DateOnly expiresOn)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO fleet.compliance_documents (\"Id\", \"TenantId\", \"Type\", \"DriverUserId\", \"ExpiresOn\") VALUES (@id, @tenant, @type, @driver, @expires)",
            connection);
        command.Parameters.AddWithValue("id", Guid.NewGuid());
        command.Parameters.AddWithValue("tenant", _tenantA);
        command.Parameters.AddWithValue("type", type.ToString());
        command.Parameters.AddWithValue("driver", driverUserId);
        command.Parameters.AddWithValue("expires", expiresOn);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    private async Task<long> TripCountAsync(Guid routeId)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM routes.trips WHERE \"RouteId\" = @id", connection);
        command.Parameters.AddWithValue("id", routeId);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task AssertBlockedAsync(HttpResponseMessage response, string plate, string document, DateOnly expiredOn)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>())!;
        Assert.Equal(BlockedTitle, problem.Title);
        Assert.Contains($"El autocar {plate} no puede salir", problem.Detail, StringComparison.Ordinal);
        Assert.Contains(document, problem.Detail, StringComparison.Ordinal);
        Assert.Contains(expiredOn.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture), problem.Detail, StringComparison.Ordinal);
    }
}
